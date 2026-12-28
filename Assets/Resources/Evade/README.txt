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
   - Single-image nextbots:
       * Name both files with the same stem: <stem>.png + <stem>.mp3
       * Each image strictly pairs 1-to-1 with its matching audio stem (case-insensitive).
   - Multi-variant nextbots (<stem>__NN.png + <stem>.mp3):
       * Name multiple image variants with double-underscore suffixes:
         e.g. 06_amogus__01.png, 06_amogus__02.png, 06_amogus__03.png + 06_amogus.mp3
       * All variants count as ONE distinct nextbot with equal spawn chance.
       * Once per round, the server randomly picks ONE variant for the entire round and replicates
         its texture index via ChaserSpawn and late-join snapshots so every player sees the same picture.
       * All variants strictly pair with <stem>.mp3 regardless of which picture was chosen.
   - Included nextbots (7 total):
       * 01_whistle.png                         <-> 01_whistle.mp3   (Josh Hutcherson Whistle)
       * 02_saul.png                            <-> 02_saul.mp3      (Saul Goodman)
       * 03_yippee.png                          <-> 03_yippee.mp3    (TBH Creature / Yippee, transparent RGBA)
       * 04_heheheha.png                        <-> 04_heheheha.mp3  (Clash Royale King / HeHeHeHa)
       * 05_mrbeast.png                         <-> 05_mrbeast.mp3   (MeatCanyon MrBeast, transparent RGBA)
       * 06_amogus__01/02/03.png                <-> 06_amogus.mp3    (3 yellow Amogus transparent variants)
       * 07_johncena.png                        <-> 07_johncena.mp3  (Pixelated John Cena, point-filtered)
   - Adding more nextbots later: drop matching pairs like 08_mybot.png + 08_mybot.mp3 (or 08_mybot__01.png,
     08_mybot__02.png + 08_mybot.mp3) into the two folders. If an extra image has no matching audio yet,
     Evade falls back to any unclaimed clip in Audio/ (or a procedural 3D loop if Audio/ is empty).
