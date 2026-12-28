Drop looping 3D chaser audio clips (.mp3, .wav, .ogg) into this folder.
Evade loads all AudioClips from Resources/Evade/Audio automatically with zero code changes.
Every audio clip pairs by filename base stem (ignoring extension and optional __NN suffix, case-insensitive)
with its chaser image in Resources/Evade/Chasers:
- Single pair:          <stem>.png <-> <stem>.mp3 (e.g. 01_whistle.png <-> 01_whistle.mp3)
- Multi-variant image:  <stem>__NN.png <-> <stem>.mp3 (e.g. 06_amogus__01/02/03.png <-> 06_amogus.mp3)
- Multi-variant audio:  <stem>.png <-> <stem>__NN.mp3 (e.g. 08_hunter.png <-> 08_hunter__01..07.mp3)
Multi-variant audio nextbots immediately pick a new random clip (no back-to-back repeat) whenever a clip ends,
keeping both the main and stacked boost 3D AudioSources synchronized for continuous sound.
Single short shout clips (< 1.6s, like 03_yippee.mp3 and 09_hagrid.mp3) automatically replay with a brief
natural breath gap; longer single loops (>= 1.6s) use native seamless AudioSource looping.
When no audio files are present here, Evade generates procedural looping 3D synth clips at runtime.
