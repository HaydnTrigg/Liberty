use std::sync::mpsc;
use std::thread::{self, JoinHandle};

use cpal::traits::{DeviceTrait, HostTrait, StreamTrait};
use cpal::{FromSample, SizedSample};
use liberty_platform::{Log, LogSeverity};

use super::super::mixer::{MixerRef, lock};

pub(crate) fn default_format() -> Option<(u32, u32)> {
    let device = cpal::default_host().default_output_device()?;
    let config = device.default_output_config().ok()?;
    Some((config.channels() as u32, config.sample_rate()))
}

pub(crate) struct NativeOutput {
    stop: Option<mpsc::Sender<()>>,
    thread: Option<JoinHandle<()>>,
}

fn build<T>(
    device: &cpal::Device,
    config: cpal::StreamConfig,
    mixer: MixerRef,
) -> Result<cpal::Stream, String>
where
    T: SizedSample + FromSample<f32>,
{
    let device_channels = config.channels as usize;
    let mixer_channels = lock(&mixer).channels() as usize;
    let mut mixed: Vec<f32> = Vec::new();
    let data = move |output: &mut [T], _: &cpal::OutputCallbackInfo| {
        let frames = output.len() / device_channels;
        mixed.resize(frames * mixer_channels, 0.0);
        lock(&mixer).render(&mut mixed);
        for frame in 0..frames {
            for channel in 0..device_channels {
                let sample = if channel < mixer_channels {
                    mixed[frame * mixer_channels + channel]
                } else {
                    0.0
                };
                output[frame * device_channels + channel] = T::from_sample(sample);
            }
        }
    };
    let error = |error: cpal::Error| {
        Log::once(
            LogSeverity::Warning,
            "Audio output error",
            &format!("Audio: output stream error: {error}"),
        )
    };
    device
        .build_output_stream::<T, _, _>(config, data, error, None)
        .map_err(|error| error.to_string())
}

fn open_stream(
    mixer: MixerRef,
    device_channels: u32,
    sample_rate: u32,
) -> Result<cpal::Stream, String> {
    let device = cpal::default_host()
        .default_output_device()
        .ok_or("there is no default output device")?;
    let supported = device
        .default_output_config()
        .map_err(|error| error.to_string())?;
    let config = cpal::StreamConfig {
        channels: device_channels as u16,
        sample_rate,
        buffer_size: cpal::BufferSize::Default,
    };
    let stream = match supported.sample_format() {
        cpal::SampleFormat::F32 => build::<f32>(&device, config, mixer),
        cpal::SampleFormat::F64 => build::<f64>(&device, config, mixer),
        cpal::SampleFormat::I16 => build::<i16>(&device, config, mixer),
        cpal::SampleFormat::I32 => build::<i32>(&device, config, mixer),
        cpal::SampleFormat::U16 => build::<u16>(&device, config, mixer),
        cpal::SampleFormat::U8 => build::<u8>(&device, config, mixer),
        cpal::SampleFormat::I8 => build::<i8>(&device, config, mixer),
        format => Err(format!("unsupported sample format {format:?}")),
    }?;
    stream.play().map_err(|error| error.to_string())?;
    Ok(stream)
}

impl NativeOutput {
    pub(crate) fn open(
        mixer: MixerRef,
        device_channels: u32,
        sample_rate: u32,
    ) -> Option<NativeOutput> {
        let (ready_sender, ready) = mpsc::channel::<Result<(), String>>();
        let (stop, stopped) = mpsc::channel::<()>();
        let thread = thread::Builder::new()
            .name("Liberty.Audio output".into())
            .spawn(
                move || match open_stream(mixer, device_channels, sample_rate) {
                    Ok(stream) => {
                        let _ = ready_sender.send(Ok(()));
                        let _ = stopped.recv();
                        drop(stream);
                    }
                    Err(error) => {
                        let _ = ready_sender.send(Err(error));
                    }
                },
            )
            .ok()?;
        match ready.recv() {
            Ok(Ok(())) => Some(NativeOutput {
                stop: Some(stop),
                thread: Some(thread),
            }),
            Ok(Err(error)) => {
                Log::warning(&format!("Audio: could not open the output device: {error}"));
                let _ = thread.join();
                None
            }
            Err(_) => {
                let _ = thread.join();
                None
            }
        }
    }
}

impl Drop for NativeOutput {
    fn drop(&mut self) {
        self.stop.take();
        if let Some(thread) = self.thread.take() {
            let _ = thread.join();
        }
    }
}
