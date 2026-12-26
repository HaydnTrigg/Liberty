use crate::ModalFuture;
use crate::test::Autopilot;
use crate::test::TestDriver;
use std::cell::Cell;
use std::cell::RefCell;
use std::future::Future;
use std::pin::Pin;
use std::task::Context;
use std::task::Poll;

thread_local! {
    static ROUTE_STEPS_SCRIPT: RefCell<Option<ModalFuture<()>>> = const { RefCell::new(None) };
    static ROUTE_STEPS_STEP_ENDED: Cell<bool> = const { Cell::new(false) };
}

pub struct RouteSteps;

impl RouteSteps {
    pub async fn start(script: ModalFuture<()>) {
        ROUTE_STEPS_SCRIPT.with(|cell| *cell.borrow_mut() = Some(script));
        Self::step().await;
    }
    pub async fn step() {
        if RouteStepsStep.await {
            TestDriver::finish(false, Some("the route ended without passing"));
        }
    }
    pub fn next() -> RouteStepsNext {
        RouteStepsNext { waited: false }
    }
    pub async fn when(mut done: impl FnMut() -> bool) {
        loop {
            Self::next().await;
            if done() && !TestDriver::done() {
                return;
            }
        }
    }
    pub async fn every(mut update: impl FnMut()) {
        loop {
            Self::next().await;
            update();
        }
    }
    pub async fn wait(time: u64) {
        let start = Autopilot::game_now();
        Self::when(|| Autopilot::game_now().wrapping_sub(start) > time).await;
    }
    pub async fn until(done: impl FnMut() -> bool, time: u64, why: &str) {
        Self::until_why(done, time, || why.to_string()).await;
    }
    pub async fn until_why(
        mut done: impl FnMut() -> bool,
        time: u64,
        mut why: impl FnMut() -> String,
    ) {
        let start = Autopilot::game_now();
        Self::when(|| {
            if done() {
                return true;
            }
            if Autopilot::game_now().wrapping_sub(start) > time {
                TestDriver::finish(false, Some(&why()));
            }
            false
        })
        .await;
    }
    pub async fn fail<T>(why: &str) -> T {
        Self::next().await;
        Self::end(false, why).await
    }
    pub async fn end<T>(passed: bool, why: &str) -> T {
        TestDriver::finish(passed, Some(why));
        loop {
            Self::next().await;
        }
    }
    pub async fn join_server() {
        loop {
            Self::next().await;
            if TestDriver::find_server() {
                break;
            }
        }
        if TestDriver::join_server().await {
            TestDriver::report("character started");
        }
    }
}

struct RouteStepsStep;

impl Future for RouteStepsStep {
    type Output = bool;
    fn poll(self: Pin<&mut Self>, context: &mut Context<'_>) -> Poll<bool> {
        let Some(mut script) = ROUTE_STEPS_SCRIPT.with(|cell| cell.borrow_mut().take()) else {
            return Poll::Ready(false);
        };
        ROUTE_STEPS_STEP_ENDED.set(false);
        if script.as_mut().poll(context).is_ready() {
            return Poll::Ready(true);
        }
        ROUTE_STEPS_SCRIPT.with(|cell| *cell.borrow_mut() = Some(script));
        if ROUTE_STEPS_STEP_ENDED.get() {
            Poll::Ready(false)
        } else {
            Poll::Pending
        }
    }
}

pub struct RouteStepsNext {
    waited: bool,
}

impl Future for RouteStepsNext {
    type Output = ();
    fn poll(mut self: Pin<&mut Self>, _context: &mut Context<'_>) -> Poll<()> {
        if self.waited {
            return Poll::Ready(());
        }
        self.waited = true;
        ROUTE_STEPS_STEP_ENDED.set(true);
        Poll::Pending
    }
}
