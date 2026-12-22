use crate::ClientCensus;
use crate::test::TestDriver;
use crate::test::TestRoute;

pub struct CensusRoute;

impl CensusRoute {
    pub const ROUTE: TestRoute = TestRoute::new("census", || Box::pin(Self::run()));
    async fn run() {
        let path = TestDriver::variable("LIBERTY_TEST_CENSUS").or_else(|| {
            TestDriver::variable("LIBERTY_USER_DATA").map(|folder| format!("{folder}\\census.txt"))
        });
        let Some(path) = path else {
            TestDriver::finish(
                false,
                Some("neither LIBERTY_TEST_CENSUS nor LIBERTY_USER_DATA is set"),
            );
            return;
        };

        let start = TestDriver::milliseconds();
        if !ClientCensus::write(&path) {
            TestDriver::finish(false, Some("the census could not be written"));
            return;
        }
        TestDriver::report(&format!(
            "census written in {} ms",
            TestDriver::milliseconds() - start
        ));
        TestDriver::finish(true, None);
    }
}
