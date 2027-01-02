import { attachAudio } from "./audio.js";

const element = id => document.getElementById(id);
const [stage, screen, panel, text, progress, notice] = ["stage", "screen", "panel", "text", "progress", "notice"].map(element);
const buttons = ["play", "download", "update", "reload", "replace"].map(element);
const parameters = new URLSearchParams(location.search);
const size = { width: screen.width, height: screen.height };
const stored = (name, fallback) => localStorage.getItem(`liberty.${name}`) ?? fallback;
const build = stored("build", "release");
let worker = null;
let transferred = false;
let started = false;
let playing = false;
let failed = false;
let pressed = 0;

const show = (message, ...shown) => {
    text.textContent = message;
    progress.hidden = true;
    for (const button of buttons) {
        button.hidden = !shown.includes(button.id);
    }
};

const showProgress = (message, value) => {
    show(message);
    progress.hidden = false;
    if (value === undefined) {
        progress.removeAttribute("value");
    } else {
        progress.value = value;
    }
};

const fail = message => {
    if (failed) {
        return;
    }
    failed = true;
    playing = false;
    stage.classList.remove("playing");
    panel.classList.add("failed");
    show(started ? `Liberty has stopped.\n\n${message}` : message, "reload");
};

const megabytes = bytes => `${Math.round(bytes / 1000000).toLocaleString()}\u00a0MB`;

const send = message => worker.postMessage(message);

const pixelSize = entry => {
    const pixels = entry.devicePixelContentBoxSize?.[0];
    return {
        width: Math.max(1, pixels ? pixels.inlineSize : Math.round(entry.contentRect.width * devicePixelRatio)),
        height: Math.max(1, pixels ? pixels.blockSize : Math.round(entry.contentRect.height * devicePixelRatio)),
    };
};

const observePixels = (target, callback) => {
    const observer = new ResizeObserver(entries => callback(pixelSize(entries[entries.length - 1])));
    try {
        observer.observe(target, { box: "device-pixel-content-box" });
    } catch {
        observer.observe(target);
    }
};

const resize = ({ width, height }) => {
    if (width === size.width && height === size.height) {
        return;
    }
    size.width = width;
    size.height = height;
    if (transferred) {
        send({ kind: "resize", width, height });
    } else {
        screen.width = width;
        screen.height = height;
    }
};

const SOFTWARE_ADAPTER = /swiftshader|llvmpipe|lavapipe|softpipe|warp|basic render|software/i;
const DOWNLOAD_LINK_MILLISECONDS = 60000;

const WIREFRAME_VERTEX = "attribute vec2 position; uniform vec2 scale; void main() { gl_Position = vec4(position * scale, 0.0, 1.0); }";
const WIREFRAME_FRAGMENT = "precision mediump float; void main() { gl_FragColor = vec4(0.2); }";

const showWireframe = async () => {
    const canvas = element("wireframe");
    const gl = canvas.getContext("webgl2", { antialias: true });
    const response = await fetch("wireframe.bin");
    if (!gl || !response.ok) {
        return;
    }
    const data = await response.arrayBuffer();
    const [vertices, edges] = new Uint32Array(data, 4, 2);
    const [aspect] = new Float32Array(data, 12, 1);
    const wide = vertices > 65536;
    const program = gl.createProgram();
    for (const [type, source] of [[gl.VERTEX_SHADER, WIREFRAME_VERTEX], [gl.FRAGMENT_SHADER, WIREFRAME_FRAGMENT]]) {
        const shader = gl.createShader(type);
        gl.shaderSource(shader, source);
        gl.compileShader(shader);
        gl.attachShader(program, shader);
    }
    gl.bindAttribLocation(program, 0, "position");
    gl.linkProgram(program);
    gl.useProgram(program);
    gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer());
    gl.bufferData(gl.ARRAY_BUFFER, new Int16Array(data, 16, vertices * 2), gl.STATIC_DRAW);
    gl.enableVertexAttribArray(0);
    gl.vertexAttribPointer(0, 2, gl.SHORT, true, 0, 0);
    gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, gl.createBuffer());
    gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, new (wide ? Uint32Array : Uint16Array)(data, 16 + vertices * 4, edges * 2), gl.STATIC_DRAW);
    gl.enable(gl.BLEND);
    gl.blendFunc(gl.ONE, gl.ONE);
    const scale = gl.getUniformLocation(program, "scale");
    observePixels(canvas, ({ width, height }) => {
        canvas.width = width;
        canvas.height = height;
        gl.viewport(0, 0, width, height);
        gl.uniform2f(scale, Math.max(1, aspect * height / width), Math.max(1, width / height / aspect));
        gl.clear(gl.COLOR_BUFFER_BIT);
        gl.drawElements(gl.LINES, edges * 2, wide ? gl.UNSIGNED_INT : gl.UNSIGNED_SHORT, 0);
    });
};

const actions = {
    needData: message => {
        if (message.downloadBytes > 0) {
            show(`Download the game data to play (${megabytes(message.downloadBytes)}).`, "download");
        } else {
            show("The game data could not be found on this site. Reload the page to try again.", "reload");
        }
    },
    dataProgress: message => {
        showProgress(`Downloading the game data: ${megabytes(message.doneBytes)} of ${megabytes(message.totalBytes)}`, message.totalBytes > 0 ? message.doneBytes / message.totalBytes : 0);
    },
    dataFailed: message => {
        text.textContent = `The game data could not be downloaded: ${message.text}\n\n${text.textContent}`;
    },
    dataReady: () => show("Ready to play.", "play", "replace"),
    dataUpdate: message => {
        if (!started) {
            element("update").textContent = `Update the game data (${megabytes(message.downloadBytes)})`;
            show("Ready to play. This site has newer game data.", "play", "update", "replace");
        }
    },
    running: () => {
        playing = true;
        stage.classList.add("playing");
        screen.focus();
        send({ kind: "focus" });
        send({ kind: "visible", visible: !document.hidden });
    },
    ended: () => {
        playing = false;
        stage.classList.remove("playing");
        if (document.fullscreenElement) {
            document.exitFullscreen();
        }
        show("Liberty has ended.", "reload");
    },
    error: message => fail(message.text),
    messageBox: message => {
        const dialog = document.createElement("dialog");
        const close = document.createElement("button");
        close.textContent = "OK";
        close.onclick = () => dialog.close();
        dialog.append(`${message.caption}: ${message.text} `, close);
        dialog.onclose = () => dialog.remove();
        stage.append(dialog);
        dialog.showModal();
    },
    mode: message => {
        if (message.fullscreen && !document.fullscreenElement) {
            enterFullScreen().catch(() => send({ kind: "fullscreen", active: false }));
        } else if (!message.fullscreen && document.fullscreenElement) {
            document.exitFullscreen();
        }
    },
    cursor: message => { screen.style.cursor = message.visible ? "default" : "none"; },
    title: message => { document.title = message.text; },
    downloadFile: message => {
        const link = document.createElement("a");
        link.href = URL.createObjectURL(new Blob([message.bytes]));
        link.download = message.name;
        link.click();
        setTimeout(() => URL.revokeObjectURL(link.href), DOWNLOAD_LINK_MILLISECONDS);
    },
    movies: message => {
        element("movies").checked = message.on;
        localStorage.setItem("liberty.movies", message.on ? "on" : "off");
    },
};

const enterFullScreen = async () => {
    await stage.requestFullscreen({ navigationUI: "hide" });
    await navigator.keyboard?.lock?.(["Escape"]);
};

const play = async () => {
    started = true;
    showProgress("Starting");
    const message = { kind: "play", arguments: parameters.get("arguments") ?? "" };
    message.arguments += element("movies").checked ? " --movies" : " --no-movies";
    const transfer = [];
    if (parameters.has("server")) {
        message.arguments += ` -s${parameters.get("server")}`;
    }
    try {
        Object.assign(message, await attachAudio());
        transfer.push(message.audioPort);
    } catch (error) {
        console.warn("Liberty plays without sound:", error);
        message.arguments += " --no-sound";
    }
    message.canvas = screen.transferControlToOffscreen();
    transferred = true;
    transfer.push(message.canvas);
    send({ kind: "screen", width: Math.round(window.screen.width * devicePixelRatio), height: Math.round(window.screen.height * devicePixelRatio) });
    worker.postMessage(message, transfer);
};

const position = event => {
    const bounds = screen.getBoundingClientRect();
    return {
        x: (event.clientX - bounds.left) * size.width / bounds.width,
        y: (event.clientY - bounds.top) * size.height / bounds.height,
    };
};

const onKey = event => {
    if (event.type === "keydown" && event.altKey && event.code === "Enter") {
        event.preventDefault();
        if (!event.repeat) {
            document.fullscreenElement ? document.exitFullscreen() : enterFullScreen().catch(() => {});
        }
        return;
    }
    if (event.metaKey || event.isComposing || event.code === "F11" || event.code === "F12") {
        return;
    }
    event.preventDefault();
    send({ kind: event.type, code: event.code, key: event.key, repeat: event.repeat, altKey: event.altKey, ctrlKey: event.ctrlKey });
};

const listen = () => {
    screen.addEventListener("keydown", onKey);
    screen.addEventListener("keyup", onKey);
    screen.addEventListener("compositionend", event => send({ kind: "ime", text: event.data }));
    screen.addEventListener("contextmenu", event => event.preventDefault());
    screen.addEventListener("focus", () => send({ kind: "focus" }));
    screen.addEventListener("blur", () => send({ kind: "blur" }));
    screen.addEventListener("wheel", event => {
        event.preventDefault();
        send({ kind: "wheel", deltaY: event.deltaY, deltaMode: event.deltaMode });
    }, { passive: false });
    screen.addEventListener("mousedown", event => {
        event.preventDefault();
        screen.focus();
        pressed |= 1 << event.button;
        send({ kind: "mousemove", ...position(event) });
        send({ kind: "mousedown", button: event.button });
    });
    addEventListener("mousemove", event => {
        if (playing && (event.target === screen || pressed !== 0)) {
            send({ kind: "mousemove", ...position(event) });
        }
    });
    addEventListener("mouseup", event => {
        if ((pressed & (1 << event.button)) !== 0) {
            pressed &= ~(1 << event.button);
            send({ kind: "mouseup", button: event.button });
        }
    });
    document.addEventListener("fullscreenchange", () => send({ kind: "fullscreen", active: document.fullscreenElement !== null }));
    document.addEventListener("visibilitychange", () => send({ kind: "visible", visible: !document.hidden }));
    addEventListener("beforeunload", event => {
        if (playing) {
            event.preventDefault();
        }
    });
    element("play").addEventListener("click", play);
    element("build").value = build;
    element("build").addEventListener("change", event => {
        localStorage.setItem("liberty.build", event.target.value);
        location.reload();
    });
    element("movies").checked = stored("movies", "on") === "on";
    element("movies").addEventListener("change", event => localStorage.setItem("liberty.movies", event.target.checked ? "on" : "off"));
    const download = () => {
        navigator.storage.persist?.();
        showProgress("Downloading the game data");
        send({ kind: "download" });
    };
    element("download").addEventListener("click", download);
    element("update").addEventListener("click", download);
    element("reload").addEventListener("click", () => location.reload());
    element("replace").addEventListener("click", () => send({ kind: "replace" }));
};

const checkAdapter = adapter => {
    const info = adapter.info ?? {};
    const { vendor, architecture, device, description } = info;
    const fallback = Boolean(info.isFallbackAdapter || adapter.isFallbackAdapter);
    const name = [vendor, architecture, device, description].filter(Boolean).join(" ");
    const software = fallback || SOFTWARE_ADAPTER.test(name);
    console.info("Liberty: graphics adapter", { vendor, architecture, device, description, fallback, software });
    if (software) {
        element("adapter").textContent = name || "unknown adapter";
        notice.hidden = false;
    }
};

const missing = async () => {
    if (!isSecureContext) {
        return "Liberty needs a secure page. Open it with an https:// address.";
    }
    const adapter = await navigator.gpu?.requestAdapter({ powerPreference: "high-performance" });
    if (!adapter) {
        return "Liberty needs WebGPU, which this browser does not offer on this computer. Use a current version of Chrome, Edge, Firefox or Safari.";
    }
    checkAdapter(adapter);
    if (!navigator.storage?.getDirectory || !screen.transferControlToOffscreen) {
        return "Liberty needs the origin private file system and OffscreenCanvas, which this browser does not offer. A private window can be the reason.";
    }
    return null;
};

const configuration = async () => {
    try {
        const response = await fetch("config.json", { cache: "no-cache" });
        return response.ok ? await response.json() : {};
    } catch {
        return {};
    }
};

const start = async () => {
    const reason = await missing();
    if (reason) {
        panel.classList.add("failed");
        show(reason);
        return;
    }
    worker = new Worker(`./worker.js?build=${build}`, { type: "module" });
    worker.onmessage = event => actions[event.data.action]?.(event.data);
    worker.onerror = event => fail(event.message ?? "The game program could not be loaded.");
    listen();
    observePixels(screen, resize);
    showProgress("Loading");
    const data = parameters.get("data") ?? (await configuration()).data ?? "";
    send({
        kind: "prepare",
        exe: new URL("exe/", location.href).href,
        data: data ? new URL(data, location.href).href : "",
        settings: parameters.get("settings"),
    });
};

showWireframe().catch(() => {});
start();
