<h1 align="center">OpusFX</h1>

<p align="center">
  Realistic death physics, dying reactions and gore for single-player Tarkov.<br>
  They stagger, hold their wounds, crawl and choke. No two deaths are the same.<br>
  <b>SPT 5.0.x</b> · works with <b>Fika</b> · version <b>5.6.0</b>
</p>

<p align="center">
  <img src="docs/stairs.jpg" alt="Blood on the wall under a staircase, bodies on the floor" width="820">
</p>

> [!WARNING]
> Very graphic violence.

OpusFX only changes what you see and hear. Health, damage, kills and loot stay the same.

[What it does](#what-it-does) · [Stagger](#how-the-stagger-works) · [Screenshots](#screenshots) · [Install](#install) · [Settings](#settings) · [Fika](#playing-with-fika) · [Build](#build-it-yourself) · [Credits](#credits) · [License](#license)

## What it does

**How they go down** ([explained below](#how-the-stagger-works))

- **Staggering:** a dying bot fights for balance and takes real steps before he falls.
- **Hands on the wound:** he drops the gun, presses his hands on the wound and folds over it.
- **Shot while running:** he stumbles on, bent over, and can crash into a wall.
- **On the ground** some still struggle, choke or crawl away before they go limp.
- **In their own voice:** they cough, groan and drown in the voice they had in the game.

**What bullets and grenades do**

- **Bullet holes** are real holes, cut live into clothes and body, with exit wounds on the other side.
- **More hits, more damage:** flesh tears, cloth soaks through, and the chest or belly can open up.
- **Arms, hands, legs and heads** can come off. Caliber and ammo decide the chance, and heads break in stages.
- **Grenades** can tear a body in half at the waist.

**Blood**

- Splatter that runs down walls, pumping stumps, clots and mist.
- A smear on the floor behind a bot that crawls.
- Pools that grow for about half a minute. The wound decides how big they get.

**Extras**

- Helmets can fly off on a fatal headshot. That's only for looks, the real one stays in the loot.
- Murphy mode, off by default: he stays on his feet until you stop shooting. [See it](#screenshots)

## How the stagger works

<p align="center">
  <a href="docs/OpusFX-examples.mp4"><img src="docs/stagger.webp" alt="Two bots stagger, lose their balance and go down" width="720"></a><br>
  <sub><a href="docs/OpusFX-examples.mp4">▶ Full video with sound</a></sub>
</p>

Normally a dead bot goes limp at once. With OpusFX he is already dead for the game, but his body keeps some muscle for a moment. The stagger has no canned animations: physics moves the body, so every fall comes out different.

**1. Where he was hit decides how he goes down**

| Hit | What happens |
|---|---|
| Head | He drops on the spot, no stagger, no sound. |
| Chest, belly or arm | He staggers or crumples. Staggering is more likely when he was moving (80%) than when he stood still (50%). |
| Leg | The leg gives way. He tries to stay up on the other one. |
| Killed by an explosion | He gets thrown, no stagger. |

**2. He fights for balance**

- He tries to keep his hips over his feet. When he tips, he takes a step to catch himself, then another one, until he can't.
- A stagger lasts around two seconds, a crumple about one.
- **The round matters.** After a 9 mm he can stumble on for a while. A .338 ends it quickly.
- More hits while he staggers jolt him around and can bring him down sooner.

**3. He grabs the wound**

- **Chest or belly:** he drops the gun, both hands go to the wound and he folds over it.
- **Arm:** the good hand holds the hurt arm.
- **Leg:** he bends down and reaches for it.
- When he is about to fall, his arms come out to catch the ground.

**4. If he was running, he keeps going**

He runs on for a few steps, bent over and slower and slower. If a wall is close to his path, he often ends up in it, hangs there for a moment and slides down. That can leave a trail of blood on the wall.

<p align="center">
  <img src="docs/falling.webp" alt="A bot staggers off a walkway and falls" width="720"><br>
  <sub>He does not look where he is going: if there is an edge, he falls.</sub>
</p>

**5. On the ground**

Some are not done yet: they choke, gasp or press on the wound for a few seconds, and some manage to turn over. Others try to crawl away on their belly and leave a trail of blood. Then they run out of air and go limp.

<p align="center">
  <a href="docs/OpusFX-crawl.mp4"><img src="docs/crawl.webp" alt="A bot holds his wound, goes down and crawls away" width="720"></a><br>
  <sub><a href="docs/OpusFX-crawl.mp4">▶ More crawling</a></sub>
</p>

The crawl follows the game's own crawling movement, read from your game while it runs. Nothing of the game is in the mod.

**What you hear** is his own voice from the game: clear at first, then wet, then drowned, one sound at a time. In the pauses comes a soft gurgle, and some rattle at the end. Liked the sounds from before 5.6 better? Turn on "Use the old sounds".

**Make it yours** in F12, group 6 (Falling) and 7 (Dying). The settings marked * need "Advanced settings".

| Setting | What it does | Default |
|---|---|---|
| Stagger chance | how often a hit makes him stagger instead of crumple | 50% |
| Stagger chance when moving | the same for bots on the move | 80% |
| Runs on when hit running | how often a runner keeps going | 90% |
| Arms and pain | hands to the wound, folding over, wincing | on |
| Struggle chance | how often they still fight on the ground | 65% |
| Crawl chance | how often he tries to crawl away on his belly | 45% |
| Use the old sounds | the dying sounds from before 5.6 | off |
| Fight for balance * | how long they stay up | 1.3 |
| Extra steps * | up to this many more steps | 4 |
| Stagger speed * | how fast and far they stumble | 1.2 |
| Stagger violence * | how hard they get thrown around, 0 is calm | 1.3 |

Want it calmer? Turn "Stagger violence" and "Extra steps" down first. Want them to just drop? Turn "Realistic falling" off.

## Screenshots

<details>
<summary><b>Show them (graphic)</b></summary>
<br>

| Opened up | Torn in half | Blood on the wall |
|:---:|:---:|:---:|
| <img src="docs/chest.jpg" alt="Body with an opened chest" width="270"> | <img src="docs/torn-in-half.jpg" alt="Body torn in half by a grenade" width="270"> | <img src="docs/wall.jpg" alt="Blood running down a brick wall" width="270"> |

The pictures were taken during development, so details can look a little different now.

**Murphy mode**

<img src="docs/murphy.webp" alt="Murphy mode: a bot stays up while he is being shot" width="600">

</details>

## Install

1. Download the zip from **Releases**.
2. Unpack it into your SPT folder. You should end up with `BepInEx/plugins/OpusFX/OpusFX.dll`.
3. Start the game.

The zip also has `SPT_Runtime/user/mods/OpusFX.Server`. You only need it on the server, and only if you use a [headless client](#settings-of-a-headless-client). Without one you can leave it out.

To remove it, delete `BepInEx/plugins/OpusFX` and `SPT_Runtime/user/mods/OpusFX.Server`.

| Your SPT version | Use |
|---|---|
| 5.0.x | the newest version from Releases |
| 4.1.7 | no download and no updates. The old code (4.8.2) is on the branch [`spt-4.1`](../../tree/spt-4.1) if you want to build it yourself |

Don't run it together with another gore or dismemberment mod. HollywoodFX is optional, OpusFX works with or without it.

## Settings

Press **F12** in the game and open **OpusFX**. Everything can be changed or turned off there:

| Group | What's in it |
|---|---|
| 1. Bullet wounds | holes, exit wounds, opened bodies |
| 2. Heads, arms and legs | what can come off, and how often |
| 3. Explosions | torn bodies, guts, throw force |
| 4. Blood | amount, brightness, stumps, mist |
| 5. Blood on walls and floors | splats, pools, runs |
| 6. Falling | staggering, holding wounds, running on |
| 7. Dying | struggling and sounds |
| 8. Extras | helmets, Murphy mode |
| 9. Reset and testing | back to default |

Tick **Advanced settings** at the top of the F12 menu for the fine tuning.

**Low FPS?** Turn down "Gore around holes", "Max loose pieces", "Hanging guts" and "Blood amount".

## Playing with Fika

Everyone who wants to see it installs it on their own PC.

Since 5.6 everybody also sees **the same fall**: one PC works it out, the others follow it, and the body lies in the same spot for all of you. The same arms, hands, legs and heads come off, too. For that, the **host or the headless client needs OpusFX too**. It costs about 4 KB/s for each body while it falls. Small things like single drops of blood still differ. Without OpusFX on the host everything works like before, each PC on its own.

**The settings of the host count for everybody** during the raid: falling, limbs, explosions, helmets and Murphy mode. Your own come back afterwards, and blood, sounds and the look of wounds always stay your own.

Everybody needs the same version of OpusFX.

### Settings of a headless client

A headless has no F12 menu, so there is a page for it:

1. Put `OpusFX.Server` from the zip on the PC that runs the SPT server, and restart the server.
2. Put OpusFX on the headless and start it.
3. Open `/opusfx/` on your server's address in a browser, or click "Settings of the headless" in F12 under "8. Extras". Sign in with the admin account of your SPT server.

Don't want the page? The same settings are in `BepInEx/config/local.opusfx.cfg` on the headless. It is read again for every raid, so you can simply copy yours over.

## Build it yourself

You need the .NET 10 SDK and your own SPT 5.0.x install that was started at least once. No game files are in this repository.

```
dotnet build OpusFX.csproj -c Release -p:GameDir="C:\path\to\SPT"
dotnet build server/OpusFX.Server.csproj -c Release -p:GameDir="C:\path\to\SPT"
```

| File | What it is |
|---|---|
| `src/OpusFX.cs` | the mod |
| `src/Bridge.cs`, `src/Numbers.cs`, `src/Spray.cs` | the parts that deal with the game engine of SPT 5.0.x |
| `src/Shared.cs`, `src/Link.cs`, `src/Panel.cs` | the same fall for everybody over Fika, and the settings of the headless |
| `src/Motion.cs` | reads the crawl from your game |
| `src/OldSounds.cs` | the dying sounds from before 5.6 |
| `server/` | OpusFX.Server, the page for the headless |
| `src/art.bin`, `src/sounds.bin`, `src/oldsounds.bin` | pictures, models and sounds, packed into the dll |

What changed in each version is in the [changelog](CHANGELOG.md).

## Credits

- **Code, models and effects:** made by Claude (Anthropic).
- **Ideas, direction and testing in the game:** [Sed93](https://github.com/Sed93).
- **Base pictures, some base models and the choking and breathing sounds:** generated with [Ludo.ai](https://ludo.ai), then edited.

This mod was written with AI. Coughs, groans, the crawl, blood decals and clothes come from each player's own game while it runs, and are not included here.

## License

[CC BY-NC-SA 4.0](LICENSE). OpusFX is free and stays free:

- **You may** use it, change it and share it, also in your own mods.
- **Give credit:** link to this repository and say what you changed.
- **Never sell it.** No paid downloads, no paywalls, also not for changed versions.
- **Keep it free:** what you make from it has to stay under this same license.

> Based on OpusFX: https://github.com/Sed93/OpusFX

Not affiliated with Battlestate Games or the SPT team.
