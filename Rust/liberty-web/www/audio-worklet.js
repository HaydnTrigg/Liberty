class LibertyOutput extends AudioWorkletProcessor {
    constructor(options) {
        super();
        const settings = options.processorOptions ?? {};
        this.channels = settings.channels ?? 2;
        this.jitterFrames = settings.jitterFrames ?? 2048;
        this.reportCalls = settings.reportCalls ?? 94;
        this.queue = [];
        this.offset = 0;
        this.queued = 0;
        this.playing = false;
        this.blocks = 0;
        this.consumed = 0;
        this.underruns = 0;
        this.calls = 0;
        this.source = null;
        this.port.onmessage = event => {
            if (event.data && event.data.port) {
                this.source = event.data.port;
                this.source.onmessage = message => this.receive(message.data);
            }
        };
    }

    receive(block) {
        if (!(block instanceof Float32Array)) {
            return;
        }
        this.queue.push(block);
        this.queued += block.length / this.channels;
        this.blocks++;
    }

    process(inputs, outputs) {
        const output = outputs[0];
        const frames = output[0].length;
        if (!this.playing && this.queued >= this.jitterFrames) {
            this.playing = true;
        }
        let written = 0;
        if (this.playing) {
            while (written < frames && this.queue.length > 0) {
                const block = this.queue[0];
                const count = Math.min(block.length / this.channels - this.offset, frames - written);
                for (let channel = 0; channel < output.length; channel++) {
                    const samples = output[channel];
                    const source = Math.min(channel, this.channels - 1);
                    for (let index = 0; index < count; index++) {
                        samples[written + index] = block[(this.offset + index) * this.channels + source];
                    }
                }
                written += count;
                this.offset += count;
                if (this.offset * this.channels >= block.length) {
                    this.queue.shift();
                    this.offset = 0;
                }
            }
            this.queued -= written;
            this.consumed += written;
            if (written < frames) {
                this.underruns++;
                this.playing = false;
            }
        }
        for (let channel = 0; channel < output.length; channel++) {
            output[channel].fill(0, written);
        }
        this.calls++;
        if (this.source && this.calls % 8 === 0) {
            this.source.postMessage({ consumed: this.consumed, underruns: this.underruns });
        }
        if (this.calls % this.reportCalls === 0) {
            this.port.postMessage({ blocks: this.blocks, consumed: this.consumed, underruns: this.underruns, queued: this.queued });
        }
        return true;
    }
}

registerProcessor("liberty-output", LibertyOutput);
