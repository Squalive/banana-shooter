Evade Mode Asset Drop-In Guide
===============================

Replace or add files in these folders inside Assets/Resources/Evade/ without editing any C# code:

1. Vote Menu Icon:
   - Path: Assets/Resources/Evade/VoteIcon.png (remove VoteIcon.bmp when adding VoteIcon.png)
   - Loaded via Resources.Load<Texture2D>("Evade/VoteIcon").
   - Falls back to a runtime procedural icon if no texture exists.

2. Chaser Pictures (Checkpoint 2+):
   - Folder: Assets/Resources/Evade/Chasers/
   - Drop any .png / .jpg / .bmp images (delete placeholder_*.bmp to use only your own).
   - Loaded automatically via Resources.LoadAll<Texture2D>("Evade/Chasers").

3. Chaser Looping 3D Audio (Checkpoint 2+):
   - Folder: Assets/Resources/Evade/Audio/
   - Drop any .wav / .ogg / .mp3 clips.
   - Loaded automatically via Resources.LoadAll<AudioClip>("Evade/Audio").
   - If a clip shares the same filename (without extension) as a chaser picture, that chaser automatically uses that clip; otherwise a clip is chosen from the folder pool, or a procedural synth loop plays as fallback.
