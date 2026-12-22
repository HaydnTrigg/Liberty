const folder = new URL(self.location.href).searchParams.get("build") === "debug" ? "pkg-debug" : "pkg";

Error.stackTraceLimit = 50;

const loaded = import(`./${folder}/liberty_web.js`).then(async module => {
    await module.default();
    return module;
});

const fail = error => self.postMessage({ type: "platform", action: "error", text: String(error?.message ?? error) });

self.addEventListener("unhandledrejection", event => fail(event.reason));
loaded.then(() => self.postMessage({ type: "platform", action: "loaded" }), () => {});

self.onmessage = async event => {
    (await loaded).receive(event.data);
};
