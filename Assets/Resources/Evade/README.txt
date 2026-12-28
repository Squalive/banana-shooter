Evade Mode Asset Drop-In Guide
===============================

Replace or add files in these folders inside Assets/Resources/Evade/ without editing any C# code:

1. Vote Menu Icon:
   - Path: Assets/Resources/Evade/VoteIcon.png (replace VoteIcon.png with your own image)
   - Loaded via Resources.Load<Texture2D>("Evade/VoteIcon").
   - Falls back to a runtime procedural icon if no texture exists.

2. Chaser Pictures & 1-to-1 Audio Pairing:
   - Images folder: Assets/Resources/Evade/Chasers/ (.png / .jpg)
   - Audio folder:  Assets/Resources/Evade/Audio/ (.mp3 / .wav / .ogg)
   - Strict 1-to-1 stem pairing: each image in Chasers/ is automatically paired with the
     audio clip in Audio/ that has the exact same filename stem (case-insensitive, ignoring extension).
   - Included nextbot pairs:
       * 01_whistle.png  <-> 01_whistle.mp3   (Josh Hutcherson Whistle)
       * 02_saul.png     <-> 02_saul.mp3      (Saul Goodman)
       * 03_yippee.png   <-> 03_yippee.mp3    (TBH Creature / Yippee, transparent RGBA background)
       * 04_heheheha.png <-> 04_heheheha.mp3  (Clash Royale King / HeHeHeHa)
   - Adding more nextbots later: drop matching pairs like 05_mybot.png + 05_mybot.mp3 into the two folders.
     If an extra image has no same-stem audio clip yet, Evade falls back to any unclaimed clip in Audio/
     (or a procedural 3D loop if Audio/ is empty) without breaking existing 1-to-1 pairs.
