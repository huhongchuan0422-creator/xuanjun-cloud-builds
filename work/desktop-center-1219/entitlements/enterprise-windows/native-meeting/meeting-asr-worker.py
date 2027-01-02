"""Local streaming bridge for 8 kHz mono PCM16 from the meeting media process."""

import argparse
import audioop
import base64
import binascii
import json
from pathlib import Path
import sys

import numpy as np
import sherpa_onnx


# Matches the streaming recognizer's voiced-utterance endpoint minimum.
SPEECH_BOUNDARY_SAMPLES = 9600


class Speaker:
    def __init__(self, recognizer):
        self.stream = recognizer.create_stream()
        self.resampler = None
        self.resampler_epoch = None
        self.utterance_epoch = None
        self.last_voiced_epoch = None
        self.has_voiced = False
        self.untrusted_tail = False
        self.quiet_samples = 0
        self.partial = ""

    def accept(self, pcm, epoch, voiced):
        if epoch != self.resampler_epoch:
            self.resampler = None
            self.resampler_epoch = epoch
        # Exact digital silence contains no speech from an earlier permission
        # scope. Treat every nonzero sample conservatively as acoustic content.
        if voiced:
            self.quiet_samples = 0
            self.has_voiced = True
            self.last_voiced_epoch = epoch
            if self.utterance_epoch is None:
                self.utterance_epoch = epoch
            elif self.utterance_epoch != epoch:
                self.utterance_epoch = 0
        else:
            self.quiet_samples += len(pcm) // 2
        samples, self.resampler = audioop.ratecv(pcm, 2, 1, 8000, 16000, self.resampler)
        waveform = np.frombuffer(samples, dtype="<i2").astype(np.float32) / 32768
        self.stream.accept_waveform(16000, waveform)


class MeetingRecognizer:
    def __init__(self, model):
        self.recognizer = sherpa_onnx.OnlineRecognizer.from_transducer(
            tokens=str(model / "tokens.txt"),
            encoder=str(model / "encoder.int8.onnx"),
            decoder=str(model / "decoder.onnx"),
            joiner=str(model / "joiner.int8.onnx"),
            provider="cpu",
            sample_rate=16000,
            num_threads=2,
            enable_endpoint_detection=True,
        )
        self.speakers = {}

    def decode(self, speaker, source, finish=False):
        if finish:
            speaker.stream.accept_waveform(16000, np.zeros(8000, dtype=np.float32))
            speaker.stream.input_finished()
        while self.recognizer.is_ready(speaker.stream):
            self.recognizer.decode_stream(speaker.stream)
        result = self.recognizer.get_result(speaker.stream).strip()
        result_epoch = 0 if speaker.untrusted_tail or not speaker.has_voiced else (speaker.utterance_epoch or 0)
        final = finish or self.recognizer.is_endpoint(speaker.stream)
        if final and not finish:
            self.recognizer.reset(speaker.stream)
            # Reset can retain samples beyond the decoded endpoint. Conservatively
            # carry their last known epoch, or reject the next excerpt if mixed.
            speaker.untrusted_tail = speaker.utterance_epoch == 0 and bool(speaker.last_voiced_epoch)
            speaker.utterance_epoch = speaker.last_voiced_epoch
            speaker.has_voiced = False
        update = final or result != speaker.partial
        speaker.partial = "" if final else result
        if not update:
            return []
        return [{"kind": "transcript", "source": source, "text": result, "final": final, "epoch": result_epoch}]

    def handle(self, packet):
        command = packet["kind"]
        if command == "reset":
            self.speakers.clear()
            return []
        source = packet["source"]
        if not isinstance(source, str) or not source or len(source) > 128:
            raise ValueError("Invalid source")
        if command == "drop":
            self.speakers.pop(source, None)
            return []
        if command not in ("pcm", "finish"):
            raise ValueError("Unknown command")
        speaker = self.speakers.get(source)
        if speaker is None:
            if command == "finish":
                return []
            if len(self.speakers) >= 32:
                raise ValueError("Speaker limit")
            speaker = self.speakers[source] = Speaker(self.recognizer)

        if command == "finish":
            del self.speakers[source]
            return self.decode(speaker, source, finish=True)
        epoch = packet.get("epoch", 0)
        if type(epoch) is not int or not 0 <= epoch < 2**63:
            raise ValueError("Invalid acquisition epoch")
        pcm = base64.b64decode(packet["pcm"], validate=True)
        if not pcm or len(pcm) % 2 or len(pcm) > 16000:
            raise ValueError("Expected at most one second of mono PCM16")
        voiced = any(pcm)
        events = []
        if (voiced and epoch > 0 and speaker.last_voiced_epoch is not None
                and speaker.last_voiced_epoch != epoch and speaker.quiet_samples >= SPEECH_BOUNDARY_SAMPLES):
            # A measured audio boundary allows leaving an older inference lane.
            # Do not carry its features or right-context samples into the new lane.
            if speaker.has_voiced:
                events = self.decode(speaker, source, finish=True)
            speaker = self.speakers[source] = Speaker(self.recognizer)
        speaker.accept(pcm, epoch, voiced)
        decoded = self.decode(speaker, source)
        if epoch > 0 and decoded and decoded[-1]["final"] and decoded[-1]["epoch"] != epoch:
            # A completed utterance can still leave acoustic context in the reset
            # decoder. Do not reuse it for the current authorization epoch.
            self.speakers[source] = Speaker(self.recognizer)
        return events + decoded


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--model", type=Path, required=True)
    args = parser.parse_args()
    sys.stdin.reconfigure(encoding="utf-8")
    sys.stdout.reconfigure(encoding="utf-8")
    worker = MeetingRecognizer(args.model)
    print('{"kind":"ready"}', flush=True)
    for line in sys.stdin:
        try:
            if len(line) > 24000:
                raise ValueError("Request too large")
            for event in worker.handle(json.loads(line)):
                print(json.dumps(event, ensure_ascii=False), flush=True)
        except (KeyError, TypeError, ValueError, binascii.Error):
            print('{"kind":"error","code":"INVALID_PACKET"}', flush=True)


if __name__ == "__main__":
    main()
