use std::cell::Cell;
use std::cell::RefCell;
use std::future::Future;
use std::pin::Pin;
use std::task::Context;
use std::task::Poll;
use std::task::Waker;

pub type ModalFuture<T> = Pin<Box<dyn Future<Output = T>>>;

thread_local! {
    static MODAL_TASKS: RefCell<Vec<ModalTask>> = const { RefCell::new(Vec::new()) };
    static MODAL_CREATED_COUNT: Cell<u64> = const { Cell::new(0) };
    static MODAL_CURRENT: Cell<u64> = const { Cell::new(0) };
}

struct ModalTask {
    id: u64,
    future: Option<ModalFuture<()>>,
}

pub struct Modal;

impl Modal {
    pub fn run(task: impl Future<Output = ()> + 'static) {
        let id = MODAL_CREATED_COUNT.with(|count| {
            count.set(count.get() + 1);
            count.get()
        });
        MODAL_TASKS.with(|tasks| {
            tasks.borrow_mut().push(ModalTask {
                id,
                future: Some(Box::pin(task)),
            })
        });
        Self::poll(id);
    }
    pub fn is_running() -> bool {
        MODAL_TASKS.with(|tasks| !tasks.borrow().is_empty())
    }
    pub fn advance() -> bool {
        while let Some(id) = MODAL_TASKS.with(|tasks| tasks.borrow().last().map(|task| task.id)) {
            if !Self::poll(id) {
                return true;
            }
        }
        false
    }
    pub fn next_frame() -> ModalNextFrame {
        ModalNextFrame { waited: false }
    }
    pub async fn sleep(milliseconds: u64) {
        if cfg!(not(target_arch = "wasm32")) {
            std::thread::sleep(std::time::Duration::from_millis(milliseconds));
        }
        Self::next_frame().await;
    }
    pub async fn settle() {
        let current = MODAL_CURRENT.with(Cell::get);
        while MODAL_TASKS.with(|tasks| tasks.borrow().last().is_some_and(|task| task.id != current))
        {
            Self::next_frame().await;
        }
    }
    pub fn clear() {
        let tasks = MODAL_TASKS.with(|tasks| std::mem::take(&mut *tasks.borrow_mut()));
        drop(tasks);
    }
    fn poll(id: u64) -> bool {
        let future = MODAL_TASKS.with(|tasks| {
            tasks
                .borrow_mut()
                .iter_mut()
                .find(|task| task.id == id)
                .and_then(|task| task.future.take())
        });
        let Some(mut future) = future else {
            return false;
        };
        let previous = MODAL_CURRENT.with(|current| current.replace(id));
        let finished = future
            .as_mut()
            .poll(&mut Context::from_waker(Waker::noop()))
            .is_ready();
        MODAL_CURRENT.with(|current| current.set(previous));
        MODAL_TASKS.with(|tasks| {
            let mut tasks = tasks.borrow_mut();
            if finished {
                tasks.retain(|task| task.id != id);
            } else if let Some(task) = tasks.iter_mut().find(|task| task.id == id) {
                task.future = Some(future);
            }
        });
        finished
    }
}

pub struct ModalNextFrame {
    waited: bool,
}

impl Future for ModalNextFrame {
    type Output = ();
    fn poll(mut self: Pin<&mut Self>, _context: &mut Context<'_>) -> Poll<()> {
        if self.waited {
            return Poll::Ready(());
        }
        self.waited = true;
        Poll::Pending
    }
}

pub struct ModalDialog {
    close: fn(),
}

impl ModalDialog {
    pub fn open(open: impl FnOnce(), close: fn()) -> Self {
        open();
        Self { close }
    }
}

impl Drop for ModalDialog {
    fn drop(&mut self) {
        (self.close)();
    }
}
