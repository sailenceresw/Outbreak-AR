# Outbreak AR

An augmented-reality zombie survival shooter for Android and iOS, built with **Unity 6.6** (6000.6.6f1), URP 17 and AR Foundation 6.6.

Scan your room, then hold off waves of zombies that claw up out of your floor. Turn to find them, listen for where they are, dodge acid and shoot to survive. Between fights, level up, complete daily missions and spend Supply Points on new guns. The game is played with the phone held sideways.

<p align="center">
  <img src="docs/screenshots/zombie-warzombie.jpg" alt="A rotting soldier zombie in a peaked cap reaching for the camera, with the red on-target crosshair, health and XP bars, Magnum Revolver ammo, and the fire, grenade and swap buttons" width="270">
  <img src="docs/screenshots/zombie-girl-attack.jpg" alt="A zombie girl lunging at the player at low health, with a red danger vignette, a 44 damage number and a second zombie flanking from the left" width="270">
  <img src="docs/screenshots/home-screen.jpg" alt="The home screen over the camera view: OUTBREAK title, survivor level card with XP bar, and Play, Levels, Missions, Shop and Settings buttons" width="270">
</p>
<p align="center"><em>Running on a Redmi Note 10 Pro (Android 13).</em></p>

## Screenshots

### Realistic zombies and gore
Mixamo characters and animations (walk, run, scream, bite, crawl, hit reactions), blood that sprays, pools on the floor and sticks to wounds, headshot kills that take the head off, and blood on the screen when you're hit.

<p align="center">
  <img src="docs/screenshots/gore-close.jpg" alt="A zombie close up with blood spatter across the screen" width="220">
  <img src="docs/screenshots/horde-incoming.jpg" alt="Horde Incoming warning with blood on the screen" width="220">
  <img src="docs/screenshots/headshot-death.jpg" alt="Headshot call-out over the death screen" width="220">
</p>

### Spitters and acid
Spitters hang back and lob acid at where you stand. Step aside to dodge it, or shoot it out of the air.

<p align="center">
  <img src="docs/screenshots/acid-hit.jpg" alt="Green acid splashed across the screen" width="220">
  <img src="docs/screenshots/acid-dodged.jpg" alt="Dodged call-out after stepping out of the acid's path" width="220">
</p>

### Home, missions and progression

<p align="center">
  <img src="docs/screenshots/home-screen.jpg" alt="Home screen" width="200">
  <img src="docs/screenshots/missions.jpg" alt="Mission board with survivor level, XP bar, streak and three daily missions" width="200">
  <img src="docs/screenshots/level-up.jpg" alt="Level up call-out unlocking an extra grenade every level" width="200">
  <img src="docs/screenshots/settings.jpg" alt="Settings panel with sound, vibration and reset progress" width="200">
</p>

### Arsenal shop
Spend Supply Points on new guns, upgrades and items.

<p align="center">
  <img src="docs/screenshots/shop-weapons.jpg" alt="Weapons tab: pistol, magnum revolver, pump shotgun, vector SMG and assault rifle" width="220">
  <img src="docs/screenshots/shop-upgrades.jpg" alt="Upgrades tab: damage, fire rate and ammo for each gun" width="220">
  <img src="docs/screenshots/shop-items.jpg" alt="Items tab: grenade pack, adrenaline shot and ammo cache" width="220">
</p>

## Campaign

A fever from a Halden Biotech nerve-repair trial brings the dead back. You hold out in your own home while your little sister Mira and her classmates are trapped at Halden Academy, the school built over the lab. Dr Asha Rai, the scientist who ran the trial, talks to you by radio. Your signal draws the dead toward you, so every fight buys the kids time. A short acted scene before and after each level moves the story on, spoken in Nepali with English subtitles. The cure needs blood from Patient Zero: Dinesh Karki, Mira's chemistry teacher and the trial's first volunteer.

| Chapter | Levels | What happens |
|---|---|---|
| 1: Hollow Fever | 1-4: First Contact, They're Fast Now, Hold the Line, The Brute | The outbreak reaches your home; Mira calls from the school; Asha finds your signal |
| 2: Halden Academy | 5-8: The Loudest Room, Roll Call, Karki Sir, The Stairwell | You become the bait that pulls the horde off the kids |
| 3: Nightfall | 9-12: Lights Out, Green Rain, Suraj, First Light | The power fails, acid spitters appear, and Suraj is scratched; hold until the dawn rescue |
| 4: The Cure | 13-16: Siege, Day Nine, It's Learning, The Warden | The first cure fails; Dinesh's trial diary; the fever mutates |
| 5: Patient Zero | 17-20: Everything Comes, Don't Look Down, Last Supplies, Patient Zero | Dinesh follows your signal home; beating him gives the antidote |
| 6: The Seven Trials | 21-24: Trial Two, Swollen, The Choir, The Commander | Halden ran seven trials: armoured riot police, bursting bloaters and screamers, then the riot squad's commander in Halden Tower |

Chapter 1 runs in `Level1.unity` and chapters 2-6 in `Level2.unity`. Levels follow on without reloading the scene, so you only scan the room once per scene. All level data and story text lives in `Assets/Scripts/LevelCatalog.cs`.

## Features

**Modes**
- Campaign: 24 levels over six chapters (above).
- Night 1: the first night of the story, with no weapon. Something breathes behind your wall, then it is in your room. Hold still, get low, move slowly, and decide whether to open the door.
- Endless: escalating waves with a short break between them; your ten best runs are kept.
- Hunt: zombies hide around your real room. Follow the radar and their breathing; they wake when you get close, look straight at them or shoot.
- World map: real GPS map with outbreak sites, boss nests and supply caches around you (rare caches at real parks), and rewards for walking.

**Story in the fight**
- Mira, Asha and the others notice what you do: near death, a long run of kills, the last zombie, a silence, coming back after dying. What they say depends on your choices and on how you behaved on the first night.
- People you knew come through the fight with their names over their heads, and someone says goodbye to them.
- The dead stop for a moment when they first reach you. The others start to notice.

**First minute and slow phones**
- The first game starts after a glance around the room. One walker comes, and the opening scene plays once it's down.
- Every kind of zombie arrives with the level whose story introduces it.
- Fights are timed. A phone that can't keep up is drawn lighter, and if that isn't enough it runs at a steady 30 without shadows or the ruined room.

**Every day**
- A gift for each day played, better as the week goes on. A missed day loses nothing.
- One of Mira's old voicemails with each gift, from before the outbreak. Twenty-one of them tell what she had noticed.
- Three missions a day, and one of them can be swapped.
- One reminder a day for players who ask for it. Needs the Mobile Notifications package.

**Reports**
- Crashes and which levels people reach, sent only by players who said yes. Needs Firebase; see `docs/reports.md`.
- Outbreak > Store setup in Unity shows what is left before the game can be published.

**Comfort**
- Relaxed hold: rest the phone tilted down and the view levels itself, so nobody has to hold it up at eye level. It learns the angle between levels and never pulls at the aim. Switch in the settings.

**Catching and the Zombie-dex**
- Wound a zombie and throw a trap; the catch chance rises as it weakens. Rare glowing mutants.
- The Zombie-dex shows a portrait of every kind you've met, with rarity and catch counts.

**Augmented reality**
- Depth occlusion: on phones with ARCore Depth (confirmed on a Redmi Note 10 Pro), zombies are hidden behind real furniture and walls.
- Zombies rise from the floor plane ARCore detects, with a warning first (blood seeps up and a groan comes from the spot). Later levels spawn them just out of view, a group at a time from one side, and always ahead of where you stood when the fight began. Settings > ALL AROUND brings them from every side of the room.
- Until ARCore finds the floor its height is guessed from the phone's depth readings and held still, so nothing floats up and down with your hands. Someone walking through the room isn't taken for a wall.
- ARCore light estimation drives the scene lighting, and a shadow-catcher floor receives the zombies' shadows.
- 3D positional sound: groans and footsteps come from the direction of each zombie.

- The outbreak creeps out from your feet as you scan and walk: dark veins first, then the floor, the tables, and the walls from the bottom up. It follows you from room to room. Before the first scan of each session a note asks you to clear the floor and stay off roads and stairs.
- Real things turn too. The game's own small model (0.9 million parameters, 3.7 MB, `Tools~/Spotter`) recognises cars, sofas, beds, tables, screens, fridges and plants on the phone, and they rust, crack or go black with blood. It looks only at new views, twice a second at most, and stops while Android reports the phone is hot. No pictures leave the phone.
- Your room is the level: things that glow can be searched for ammo, bandages and salvage while the dead close in. Now and then something is already in there.
- Bandages heal while you stand still. Med kits no longer appear out of nowhere.
- The scanned room turns into ruins: cracked, bloody concrete on the floor, broken brick on the walls and rusted metal on tables, with real furniture still in front. ARCore only finds large flat surfaces, so anything else stays as the camera sees it. Settings > MY ROOM switches it off.

**Story**
- Every level opens and closes with a 3D scene: Mira, Suraj, Dr Rai and Dinesh talk, gesture and blink on seven small sets, with subtitles. Tap to move on, or SKIP. STORY on the home screen replays every scene unlocked so far.
- You are a normal person at home, and dying is part of the story. At zero health you are bitten and have 60 seconds to find the antidote in your room. Too late and you turn: the room goes red, someone comes to help, and you tap HOLD ON to keep yourself from attacking them.
- Someone can stand with you. If you opened the door on the first night, Kamala is in your room until the ninth level; Suraj joins once he's cured. They walk on your real floor, keep out of your line of fire, call out zombies you can't see ("By the bed!") and bind one bad wound a level.
- Six choices change what happens. A neighbour knocks on the first night; a friend asks you to lie; the company behind it all makes an offer. People remember, fights change, and there are five endings. YOUR STORY on the home screen shows what became of everyone.
- Whoever you became comes back in a later fight with your name over their head. A friend can meet them too: CHALLENGE A FRIEND sends a code, and they enter it under PROFILE, FRIEND'S CODE.
- To check the scenes without a phone, Tools > Outbreak > Preview Story Scenes draws every line of every scene into `Logs/StoryPreview`.

**Enemies**
- Zombies wander until they notice you: by sight, up close, when shot, or from noise (a pistol carries less than a shotgun or a grenade). Only a few come at a time.
- Walkers, fast Runners, low Crawlers, acid-spitting Spitters, armoured Brutes and bosses that summon reinforcements and enrage at half health.
- Later kinds: Riot police whose vests soak body shots until they break (aim for the head, or use explosives), Bloaters that burst and hurt everything close when they die, and Screamers that call the horde unless you shoot them mid-scream. A banner names each one the first time it appears.
- Zombies curve in from the sides, walk round tables, keep apart, stagger when shot, and roar before their first attack. They stop a step and a half away and lunge in to strike; a hit throws a small one off its strike.

**Combat**
- Nine guns: PT-9 Pistol, Magnum Revolver, Pump Shotgun, Vector SMG, Hunter's Crossbow, Assault Rifle, M14 Marksman Rifle, Auto Shotgun and Longshot Sniper. Hold FIRE on automatic weapons; the DMR, crossbow and sniper pierce. The crossbow is silent, so it barely draws the horde. Carry a sidearm and a heavy gun and tap the other gun, over the health bar, to switch.
- Magazines: guns reload by themselves when they run dry, or tap RELOAD first. Slide a thumb to move the crosshair and swing the gun without turning the phone, or tap a zombie to shoot at it. Tap AIM to bring the gun up for tighter shots and stronger headshots, fired a little slower.
- Survivor perks: after each level or Endless wave, pick one of three upgrades that last for the run (Shock Rounds, Piercing Rounds, Blast Kills, Headhunter, Fast Hands, Thick Skin, Scavenger, Patch Up).
- Grenades, headshots, combos, hit-stop on kills and slow motion on a level's final kill.
- Power-ups: Rapid Fire, Hollow Points, Cryo Pulse and Shockwave. Supply drops: ammo crates and med kits.
- Gadgets, from the GADGET button (its arrow picks which): a sentry turret that shoots the nearest zombie, a proximity mine, a noise decoy that pulls the horde to it and then blows up, and barbed wire that slows and cuts. Craft them at the workbench or buy them.

**Progression**
- Survivor levels 1-30 from XP; every XP point also earns a Supply Point to spend.
- Three daily missions and a 7-day streak bonus.
- Arsenal shop: guns, three upgrades per gun (damage, fire rate, ammo) and items (Grenade Pack, Adrenaline Shot revive, Ammo Cache).
- Level select and per-level best scores, saved on the device.
- Survivor profile: name, avatar, rank and lifetime stats.
- 23 achievements with Supply Point rewards and an unlock banner.

**Presentation**
- Home screen with rendered key art, pause menu (also on the Android back button), settings for sound, vibration and graphics quality (Low uses the Performant profile and draws the 3D view at 70% resolution to stay smooth; High uses High Fidelity at full resolution with HDR, 2x MSAA, two-cascade shadows, bloom and grain).
- A tutorial coach for the first fight, replayable from Settings.
- Icons throughout the UI; shop pictures and Zombie-dex portraits are rendered from the game's own 3D models.
- Post-processing: bloom, horror colour grade, film grain and a vignette that pulses when you're hurt.
- Sound effects and particles are generated in code.

## Getting started

1. Open the project in Unity **6000.6.6f1** with Android Build Support.
2. Open `Assets/Scenes/Level1.unity`.
3. Build for Android (ARCore) or iOS (ARKit), or test in the Editor with XR Simulation.

Large binary assets are stored with Git LFS. Run `git lfs install` before cloning.

Keep the project outside OneDrive, Dropbox and other synced folders. Syncing corrupts Unity's `Library` cache and produces broken builds.

### Android build

The build targets API 36 (Android 16) with a minimum of API 30. Build from the editor with **Build > Android APK**, or from the command line with Unity Hub open and signed in:

```
Unity.exe -batchmode -quit -projectPath . -buildTarget Android -executeMethod BuildAndroid.Build
```

On machines with 8 GB of RAM, set `BEE_BUILD_THREADS=3` first, or the native compile can run out of memory. The build script also sets up the zombie materials, the Mixamo characters' textures and the zombie animator before building. The APK is written to `Builds/Android/OutbreakAR.apk`.

## Scripts

| Script | Role |
|---|---|
| `GameControllerScript` | Entry point in each scene: holds the inspector settings, adds the parts below and ticks them in order |
| `Game/LevelFlowManager` | Game state, levels, objectives, Endless waves, win, lose and retry, score |
| `Night/NightOne`, `Night/NightScreen` | The first night, scene by scene, and the little that is drawn over it |
| `Night/Stalker`, `Night/StalkerMind` | The zombie that hunts by sound and sight, and the rules it follows (tested without Unity) |
| `Game/SpawnManager` | Spawning with warnings, hordes, bosses, hunt placement |
| `Game/WeaponSystem`, `Game/Magazine`, `Game/WeaponModels` | Ammo, reloading, firing, hit detection, grenades, aim, held gun models |
| `Game/PlayerHealth`, `Game/PickupManager`, `Game/CaptureSystem`, `Game/HuntSystem` | Health, pickups and power-ups, traps, hunt radar |
| `Game/UIController`, `Game/ProgressionManager`, `Game/SceneFlow`, `Game/TutorialCoach` | HUD and menus, XP and missions, scene loads, tutorial |
| `ZombieController` | Zombie types, movement, flanking, attacks, gore, boss behaviour |
| `ZombieDex`, `CaptureTrap`, `DexMenu` | Catching and the Zombie-dex |
| `MapScreen`, `MapSites`, `GameModes` | World map, sites and caches, Endless and Hunt setup |
| `ProfileMenu`, `LifetimeStats`, `Achievements`, `AchievementsMenu` | Profile, stats and achievements |
| `AcidGlob`, `Grenade` | Spitter acid and thrown grenades |
| `RunPerks`, `PerkPicker` | Upgrades picked between fights, and the screen that offers them |
| `Arsenal`, `Inventory` | Guns, upgrades and items (saved on the device) |
| `LevelCatalog` | Level definitions and saved progress (`GameProgress`) |
| `MissionSystem`, `PlayerProfile` | Daily missions, XP, survivor level, Supply Points and streak |
| `HomeScreen`, `ShopMenu`, `MissionBoard`, `PauseMenu`, `LevelSelectMenu` | Runtime menus |
| `GameHUD` | Health and ammo panels, crosshair, threat arrows, damage numbers, screen blood, boss bar, banners, results card |
| `ARWorld`, `ARLighting` | Real floor, depth occlusion, light estimation and floor shadows |
| `UIStyle`, `UIKit`, `UIMotion` | Fonts, colours and shapes; the header, cards, bars and pips every menu is built from; press and opening motion |
| `PostFX`, `GameFX`, `GameAudio` | Post-processing, particles and generated sound |
| `Editor/BuildAndroid` | Command-line and menu Android build |
| `Game/InfectionSystem`, `Game/Infection` | The bite, the hunt for the antidote and the fallen coming back; the rules behind them |
| `Game/TurnedView` | The view from inside the zombie |
| `FallenSelf`, `NameTag` | Who turned, kept until they are put to rest, and the name over their head |
| `SmoothCamera` | Asks ARCore for a 60 fps camera picture where the phone has one, and logs the measured rate |
| `Money/` | Ads, purchases, the store page and the Night Pass. Works without any of the packages; see [docs/earning.md](docs/earning.md) |
| `GunFinish` | Finishes for the guns |
| `Game/ThrillSystem`, `Game/Thrill` | Waves of pressure, the blood rush and the lights going out; the rules behind them |
| `LevelStars`, `NextUnlock` | Three stars a level, and what the player unlocks next |
| `StoryChoices`, `StoryBoard` | The choices, everything they change, and the endings; the Your Story screen |
| `StoryScript`, `StoryPlayer` | Who is in each story scene and where; plays it with subtitles, and the journal |
| `StoryStage`, `StorySets`, `StoryActor` | A scene's camera and lights, the sets, and the people and zombies in it |
| `Editor/StoryImporter`, `Editor/StoryPreview` | Import rules for the story characters, and pictures of every scene |
| `Editor/MixamoImporter`, `Editor/MixamoCharacterSetup`, `Editor/ZombieAnimatorBuilder` | Mixamo import rules, character textures and the zombie animator |
| `Editor/WeaponArt`, `Editor/ZombieArt` | Gun materials, shop pictures, Dex portraits and home key art, rendered from the 3D models |

## Tests

The level catalog, save progress and challenge codes are plain C#, so `Tests~/run.sh` compiles them against small Unity stubs under Mono and checks the rules every build has to keep. These include: every level can be finished, spawn chances fit inside 100%, chapters come in order, the campaign ends on the final boss, unlocks only move forward, and challenge codes round-trip and reject typos.

```
sudo apt install mono-mcs mono-runtime   # or: brew install mono
bash "Tests~/run.sh"
```

GitHub Actions runs these on every pull request (`.github/workflows/logic-tests.yml`). A full Unity Android build (`unity-build.yml`) runs by hand or on a `v*` tag once the `UNITY_LICENSE`, `UNITY_EMAIL` and `UNITY_PASSWORD` secrets are set. Unity ignores the `Tests~` folder.

## Credits

- Zombie characters and animations: Adobe Mixamo.
- Story characters and their animations: [Microsoft Rocketbox](https://github.com/microsoft/Microsoft-Rocketbox), MIT licence, in `Assets/Resources/StoryCharacters`.
- The final boss, Dinesh Karki as a zombie: his Rocketbox model and pictures, changed by `Assets/Editor/BossSetup.cs` (grey skin, clouded eyes, blood), in `Assets/Resources/BossModels`. Same MIT licence.
- Salvage, supply drops (ammo can, first-aid case) and story items (keycard, acid specimen, diary): made for this game in Blender by the scripts in `Tools~/Blender`, in `Assets/Resources/Salvage`, `Pickups` and `StoryItems`. So are the crossbow and sniper (`Resources/Weapons`), the riot helmet, vest and bloater sac (`ZombieGear`), the gadgets (`Gadgets`), and the casings, grenade and trap (`FX/Models`).
- Revolver, shotgun, SMG and rifle models: [Ultimate Gun Pack](https://quaternius.com) by Quaternius (CC0).
- Story voices: spoken in Nepali by Google's Gemini speech voices (`gemini-3.8-flash-tts`). The words, how each line is spoken, and the scripts that make the recordings are in `Tools~/StoryVoices`.
- Crowd in the panic scenes (`Assets/Resources/StorySounds`): the shouts are made with ten more Gemini voices; the screams are CC0 recordings from [Wikimedia Commons](https://commons.wikimedia.org/): "VOXScrm Man eaten by alligator; screams" (Sheb Wooley, USC), "ahhh" (UncleSigmund) and "Demonic Woman Scream" (nick121087). `Tools~/StoryVoices/crowd.js` mixes them.
- Fonts: [Oswald](https://github.com/googlefonts/OswaldFont) and [Barlow Condensed](https://github.com/jpt/barlow), SIL Open Font License 1.1. The licence is in `Assets/Resources/Fonts/OFL.txt`.
- Icons: [game-icons.net](https://game-icons.net) by Lorc, Delapouite, Skoll, sbed, Guard13007 and Zeromancer, licensed [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/). Per-icon credits are in `Assets/Resources/Icons/CREDITS.txt`.
- Map tiles: © Esri, HERE, Garmin; map data © OpenStreetMap contributors.
- Object model: made from [YOLOX-Nano](https://github.com/Megvii-BaseDetection/YOLOX) by Megvii, [Apache License 2.0](https://github.com/Megvii-BaseDetection/YOLOX/blob/main/LICENSE). `Tools~/Spotter` keeps the kinds the game needs and reshapes it for a phone held sideways.
- The original zombie pack, the PT-9M pistol, the music and the gunshot sound are third-party assets owned by their respective creators.
