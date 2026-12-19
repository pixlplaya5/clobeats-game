# 🎵 Project CloBeats (PROTOTYPE)

**Project CloBeats** is a modern, customizable, and brand-new Guitar Hero clone game built from the ground up for simplicity and user-friendliness.

The main premise of the game is to be a mixture of several existing rhythm games, such as the following:
- _Clone Hero_ (main engine)
- _YARG (Rock Band)_ (main engine)
- _Hatsune Miku: Project DIVA_ (custom venue animations, **custom** characters)
- _Grease: The Official Video Game_ (motion-controlled engine)
- _roBeats! (Roblox)_ (inspiration)

## ❗ Disclaimers

> [!WARNING]
> Most of the code here is vibe-coded (made with generative AI) and is made only for fun to prove a concept.

> [!IMPORTANT]
> Anti-Piracy Notice: **Project CloBeats** is planned to **only** have songs uploaded by the community, and will **not** include any pirated songs or assets. I neither support nor endorse piracy, as it is a violation of copyright law with serious legal consequences. It is the community/uploader's responsibility to upload songs with the proper licenses and not violate copyright law. By using **Project CloBeats**, users agree not to promote or endorse piracy in any way through this platform. Complying with these principles ensures a community that respects copyright, creativity, and legal standards.

## ⚙ System Requirements
| Minimum | Recommended |
| ------- | ----------- |
| OS: Windows 7 64-bit | OS: Windows 10 64-bit |
| CPU: Intel Core i5 (4th Gen) | CPU: Intel Core i7 (6th Gen) |
| RAM: 4 GB | RAM: 8 GB |
| GPU: Intel HD Graphics | GPU: NVIDIA GeForce GTX1660 |
| GFX Backend: DirectX 11 | GFX Backend: DirectX 11 |
| Storage: 150MB available space | Storage: Depends on online downloads |

_Note: These requirements are untested and may not correspond to your actual system specs._

## 🚀 Planned Features
- **Animation Editor** – Blender/MMD style in-game animation editor that can be used to create your own MV/PV animations.
- **Custom Online Downloads** – Download community-curated songs, venue decor, and 3D models.
- **Custom Player Models** – Import custom player models in VRM 0.x format. BlendShapes and model bones will be passed through a proxy to ensure compatible animation.
- **Motion Controls** – Use a smartphone, Wii Remote, or any accel+gyro-integrated device (i.e., [OpenMote](https://openmote.io/)) to control a new motion-controlled rhythm engine coming soon!
- **Rapid/Tremolo Sustains** – When sustains show up as squiggly lines, the player can rapidly strum until the note ends.
- **Sliding Sustains** – When sliding sustains show up, keep holding the first fret of the sustain, then press the fret at the end of the sustain. (Similar to a HOPO, but a sustain is connected linearly to the end of the ending note.)
- **and more coming soon!**

## 📦 Installation

Every time the game launches, it will scan your song library in a specific folder `C:\Users\$USER\Documents\CloBeats\songs\local`, so it may take a while to start the game.

If your song library has custom songs, it will take an **ETERNITY** based on how large your library is to load for the first time thanks to a new update that will try to remux each song into a 30-second preview. A cache will be generated to ensure future game loading won't take an eternity by referencing generated song preview .WAV files and metadata via JSON.

Your song library must be less than 50 songs, but there is no definite limit on the number of songs, because I didn't test with that many songs.


In the future, when network songs are available to download, they will be saved to `C:\Users\$USER\Documents\CloBeats\songs\network`.

## 📚 Documentation
Please see the Wiki (WIP) for detailed documentation on curating for the game, making custom 3D models, and animating venues.

## 🙌 Contributing
Contributions are now welcome! Please fork the repo, make changes on your `main` branch, and submit a pull request.

You may also add a message in my official [Discord](https://discord.gg/2TUQXYpvD8) server under the `Project CloBeats Megapost` in the `#blog` channel to submit your pull request, as I am most active there.

## 📃 License
Licensed under GNU GPL-3.0. See [LICENSE](https://github.com/pixlplaya5/clobeats-game/blob/main/LICENSE) for more details.

## 🧠 Credits
Developed and maintained by **PixlPlaya5**. (one person!)

#
Project started on 10/12/2025.
