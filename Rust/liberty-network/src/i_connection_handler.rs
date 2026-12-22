use crate::ConnectResult;

pub trait IConnectionHandler {
    fn received(&mut self, message: &[u8]);

    fn disconnected(&mut self);
}

impl dyn IConnectionHandler {
    pub fn none() -> Box<dyn IConnectionHandler> {
        Box::new(Ignored)
    }
}

pub trait IClientHandler: IConnectionHandler {
    fn connected(&mut self, result: ConnectResult);
}

struct Ignored;

impl IConnectionHandler for Ignored {
    fn received(&mut self, _message: &[u8]) {}

    fn disconnected(&mut self) {}
}
