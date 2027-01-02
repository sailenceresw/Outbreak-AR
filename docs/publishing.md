# Publishing on Google Play and the App Store

Outbreak > Store setup in the Unity menu shows what is installed, signed and filled in. This page has the rest: what has to be settled first, the texts to paste, and the facts each form asks about. The answers on the forms are yours to give, so check them against the version you upload.

## Settle these first

Each of these can get the game refused or taken down.

| What | Why | How |
| --- | --- | --- |
| Map pictures | `MapScreen` loads Esri's tiles without an account. Esri asks revenue-earning apps to use an ArcGIS Location Platform account and its access tokens | Get an account and key, use another map supplier, or ship without the world map |
| Backup map and park search | `tile.openstreetmap.org` and `overpass-api.de` are shared public servers run on donations, with limits on heavy use | Read both usage policies, then use a paid supplier for a public release |
| Old files in the history | The PT-9M pistol, the first zombie pack, an ammo box and three downloaded sounds are gone from the game, but anyone can still fetch them from this public repository's history | Make the repository private, or have the history rewritten once every branch is merged |
| Mixamo zombies | Adobe lets its characters be used in games, but this repository also hands out the model files themselves | Read Adobe's Mixamo terms. A private repository avoids the question |
| Old app icon | The icon on `main` is a picture with no known source | Merge #41, which brings its own icon |
| Soldier zombie's uniform | It reads as a Nazi uniform (#55) | Merge #57 |
| Warning before play | Players walk around looking at a screen | It is in #65, which waits for #59 and #61 |

## Android

1. Project Settings > Player > Publishing Settings > Keystore Manager: make a keystore. Keep a copy and its passwords outside the project, and never commit them.
2. Raise the build number in Outbreak > Store setup. Every upload needs a higher one.
3. Build > Android App Bundle (Play Store). It stops if the bundle would be signed with Unity's debug key.
4. Upload `Builds/Android/OutbreakAR.aab` to internal testing, install it from there and play a level.
5. A personal developer account made after 13 November 2023 needs a closed test first: at least 12 testers, opted in for 14 days in a row. Then ask for production access.

On a build machine, pass the key in `OUTBREAK_KEYSTORE`, `OUTBREAK_KEYSTORE_PASS`, `OUTBREAK_KEY_ALIAS` and `OUTBREAK_KEY_PASS`.

After the upload, look at the download size Play shows. Over 200 MB, players on mobile data are warned first.

## iPhone

Needs a Mac with Xcode 26 or newer, Unity's iOS Build Support and a paid Apple Developer account.

1. Fill in the Apple team ID in Project Settings > Player > iOS.
2. Build > iOS Xcode Project. The build number is the same as on Android.
3. Open `Builds/iOS` in Xcode, choose Product > Archive, and upload it.
4. Play it through TestFlight on a real iPhone. The simulator has no camera.
5. App Store Connect asks about encryption. The game has none of its own and only uses ordinary HTTPS; the answer is yours to give.

Create the products in `docs/earning.md` in App Store Connect with the same ids. Restore purchases is in the settings, and Apple looks for it. The ads package needs an AdMob app ID and ad units of their own for iPhone.

## Store texts

**Name** (30 at most)

Outbreak AR: Zombie Survival

**Subtitle, App Store** (30 at most)

Zombies in your real room

**Short description, Play** (80 at most)

Scan your room. Zombies climb out of your real floor. Survive the story.

**Keywords, App Store** (100 at most)

zombie,augmented reality,horror,shooter,survival,room,camera,story,undead,apocalypse,fps,scary

**Description** (4,000 at most)

Your room is the level.

Scan the floor with your phone and the dead climb out of it. Turn to find them, listen for where they are, and shoot before they reach you.

You are a normal person at home when the fever starts. Your neighbour knocks. Your friends are out there. What you choose decides who makes it, and there are five endings.

WHAT'S INSIDE
• 24 story levels in six chapters, with scenes voiced in Nepali and subtitled
• Night 1: no weapon, something in your room, and a door you may not want to open
• Nine guns, grenades, traps, turrets and mines
• Armoured riot police, spitters, screamers, bloaters and bosses
• Endless waves and a hunt through your own home
• When you are bitten you have 60 seconds to find the antidote. Too late, and you see what you become

MADE FOR REAL ROOMS
• Footsteps and groans come from where each zombie stands
• On phones that can measure depth, zombies hide behind your real furniture
• Relaxed hold: keep the phone low and the view stays level

Free to play, with optional purchases and ads. The story can be finished without paying.

Play in a clear space and keep an eye on people, stairs and furniture. Contains violence, blood and horror. Needs a phone that supports ARCore or ARKit.

**What's new**

First release.

Take the line about purchases and ads out if this version has none, and the line about the world map stays out until the map is settled.

**Pictures.** Use new ones from the version you upload, taken on a phone held sideways. The ones in `docs/screenshots` are older. Leave out the ones with gore: the store page is seen by everyone.

## What the forms ask

**Data safety and App Privacy**

| Data | When | Where it goes | Why |
| --- | --- | --- | --- |
| Exact location | Only on the world map, after the player allows it | Map tiles for the area to Esri or OpenStreetMap; the position, rounded to about 100 metres, to overpass-api.de | Showing the map and finding parks |
| Camera picture, shape of the room | While playing | Stays on the phone | Placing zombies |
| Crashes, phone model, levels played, a random id | Only with Firebase installed, after a yes | Google Firebase | Fixing crashes and hard levels |
| Advertising ID, internet address | Only with the ads package installed | Google AdMob | Ads |
| What was bought | Only with the shop installed | Google Play or the App Store | Purchases |

Everything sent goes over HTTPS. There are no accounts. Reset progress in the settings erases what is on the phone.

**Age rating.** The forms ask about violence, blood, fear, purchases and ads. This game has strong fantasy violence, blood and dismembered zombies, and horror throughout. There is no gambling and there are no random paid boxes. Expect a rating for older teenagers or adults.

**Privacy policy.** The address in the game is in `StoreInfo.cs`. Use the same one on both store pages: https://github.com/sailenceresw/Outbreak-AR/blob/main/docs/privacy-policy.md

**Notes for the reviewer.** Say that the game needs a room with some floor showing and light, that a new player only has to look around slowly for a few seconds, and that location is only used on the world map. A short video of a real phone helps, because reviewers often sit at a desk.

## After it is out

Put the store address into `ShareChallenge.GameLink`. It still points to GitHub.
