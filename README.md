# OpusFX

Gore, ragdolls and dying for single-player Tarkov (SPT 4.1.7). Client mod, one file.

**Warning: very graphic violence.**

It only changes what you see and hear. Health, damage, kills and loot stay the same.

## What it does

- **Bullet holes:** real holes, cut live into clothes and body, with exit wounds on the other side.
- **Gore around every hole:** torn flesh, cloth that soaks through, and blood running down. More hits in one spot make it worse.
- **Opened bodies:** enough hits tear the chest or belly open, with ribs and organs inside.
- **Grenades:** tear bodies open or in half at the waist, with guts, flying meat and jets of blood.
- **Dismemberment:** heads, arms and legs come off. Caliber and ammo decide the chance. Bodies can be shot apart too.
- **Heads break in stages:** a piece, then more, then the rest.
- **Blood:** splatter that runs down walls, pools, pumping stumps, neck fountain, clots and mist.
- **Falling:** bots crumple, stagger and fight for balance. Fatal headshots drop them on the spot.
- **On the ground:** some still struggle, choke and reach for the wound before they go limp.
- **Helmets** can fly off on a fatal headshot. Looks only, the real one stays in the loot.
- **Fun section**, off by default: Murphy mode.

Everything can be changed or turned off in the F12 menu, sorted into nine groups, with a reset button at the bottom. Tick "Advanced settings" at the top of that menu for the fine tuning.

## Install

1. Download the zip from Releases.
2. Unpack it into your SPT folder. You should end up with `BepInEx/plugins/OpusFX/OpusFX.dll`.
3. Start the game.

HollywoodFX is recommended but optional. OpusFX works together with it.

Don't run it together with another gore or dismemberment mod.

To remove it, delete `BepInEx/plugins/OpusFX`.

## If it runs badly

Lower these in F12: "Gore around holes", "Max loose pieces", "Hanging guts" and "Blood amount".

## Build it yourself

You need the .NET SDK and your own SPT install. No game files are in this repository.

```
dotnet build -c Release -p:GameDir="C:\path\to\SPT"
```

`src/art.bin` holds the pictures and models, `src/sounds.bin` the sounds. Both end up inside the dll.

## Credits

- Code, models and effects: made by Claude (Anthropic).
- Ideas, direction and testing in the game: the owner of this repository.
- Base pictures, some base models and the choking and breathing sounds: generated with [Ludo.ai](https://ludo.ai), then edited.

This mod was written with AI. Groans, blood decals and clothes come from each player's own game while it runs, and are not included here.

## License

[CC BY-NC-SA 4.0](LICENSE). OpusFX is free and stays free:

- **You may** use it, change it and share it, also in your own mods.
- **Give credit:** link to this repository and say what you changed.
- **Never sell it.** No paid downloads, no paywalls, also not for changed versions.
- **Keep it free:** what you make from it has to stay under this same license.

> Based on OpusFX: https://github.com/Sed93/OpusFX

Not affiliated with Battlestate Games or the SPT team.
