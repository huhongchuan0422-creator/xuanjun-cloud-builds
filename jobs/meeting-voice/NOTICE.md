# Isolated meeting voice input check

Source [Chongqing dialect recording](https://commons.wikimedia.org/wiki/File:Zh,_cmn,_cyuc,_Chongqing_dialect,_维基百科,_自由的百科全书.opus) by David S. Hwang, 29 May 2018. [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/). The runner decodes and resamples a short public spoken phrase, carries it over PCMU in an isolated WebRTC connection and resamples the received signal for speech recognition. No audio is retained or distributed. Any adapted audio and the included short reference transcript are subject to the same attribution and license. No endorsement is implied.

[Qwen3-ASR-0.6B](https://huggingface.co/Qwen/Qwen3-ASR-0.6B) is used under Apache-2.0 on a temporary CPU runner. No external inference service receives the sample. A single phrase tests only the input path, not conversation, participant consent, application integration, dialect coverage or a release.
