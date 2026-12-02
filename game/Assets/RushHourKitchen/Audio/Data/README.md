# Existing audio candidates · G3

Three instrumental music loops were generated locally with ACE-Step 1.5 turbo. Forty SFX were synthesized procedurally; they are not neural sound generation. No new audio generation or paid service was used for G3.

These OGG sources are copied byte-for-byte from `outputs/audio-v1` runtime files. `source-manifest.json` records IDs and source SHA-256 values. Original WAV masters, model revision, generation seeds and mastering reports remain in the project outputs directory. Music and the final in-game mix still require the user’s listening approval.

Unity loads the clips through Addressable semantic slots (`audio.ID`), with default fallback in event profiles. The initial measured import uses Web DecompressOnLoad, not desktop Streaming. AudioMixer has Music and SFX buses with UI, Notifications and Kitchen-Ambience subgroups; it uses volume control without unsupported DSP. Exact imported samples and estimated PCM memory are recorded in `outputs/G3-QA/audio-import.json` at repository root.

The included ACE-Step license documents the generation tool, not a claim that model weights are embedded in the game.
