const CHANNELS = 2;
const JITTER_SECONDS = 0.04;

export const attachAudio = async report => {
    const context = new AudioContext({ latencyHint: "interactive" });
    context.resume();
    await context.audioWorklet.addModule("./audio-worklet.js");
    const node = new AudioWorkletNode(context, "liberty-output", {
        numberOfInputs: 0,
        numberOfOutputs: 1,
        outputChannelCount: [CHANNELS],
        processorOptions: { channels: CHANNELS, jitterFrames: Math.round(context.sampleRate * JITTER_SECONDS) },
    });
    node.connect(context.destination);
    if (report) {
        node.port.onmessage = event => report({ ...event.data, state: context.state });
    }
    const channel = new MessageChannel();
    node.port.postMessage({ port: channel.port1 }, [channel.port1]);
    return { audioPort: channel.port2, sampleRate: context.sampleRate, channels: CHANNELS };
};
