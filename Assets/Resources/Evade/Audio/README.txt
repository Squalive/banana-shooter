Drop looping 3D chaser audio clips (.mp3, .wav, .ogg) into this folder.
Evade loads all AudioClips from Resources/Evade/Audio automatically with zero code changes.
Every audio clip pairs strictly 1-to-1 by filename stem (ignoring extension, case-insensitive)
with its chaser image in Resources/Evade/Chasers:
- Single image:  <stem>.png <-> <stem>.mp3 (e.g. 01_whistle.png <-> 01_whistle.mp3)
- Multi-variant: <stem>__NN.png <-> <stem>.mp3 (e.g. 06_amogus__01/02/03.png <-> 06_amogus.mp3)
Very short shout clips (< 1.6s, like 03_yippee.mp3) automatically replay with a brief natural breath gap;
longer loops (>= 1.6s) use native seamless AudioSource looping.
When no audio files are present here, Evade generates procedural looping 3D synth clips at runtime.
