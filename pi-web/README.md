# Outbreak: Three Knocks

The Pi Browser edition of [Outbreak AR](../README.md), made for the Pi Next hackathon. It uses the real game's zombies, story characters, motion and pistol, and opens in Pi Browser with nothing to install. The first visit downloads about 6 MB.

<p align="center">
  <img src="docs/home.jpg" alt="The title screen, with the street seen through a peephole" width="190">
  <img src="docs/choice.jpg" alt="Kamala in her kitchen, and the choice to bring her home or leave her" width="190">
  <img src="docs/walk.jpg" alt="Out on the street at night, with one of the dead at arm's length" width="190">
  <img src="docs/fallen.jpg" alt="A fallen player walking at the door with their name and last words" width="190">
  <img src="docs/knock.jpg" alt="Somebody at the door, seen through the peephole" width="190">
  <img src="docs/people.jpg" alt="The shop: a firefighter standing on the street, with a price and seven others to choose from" width="190">
  <img src="docs/behind.jpg" alt="Walking the street as the riot officer, seen from behind" width="190">
  <img src="docs/dog.jpg" alt="Sheru the dog holding one of the dead by the sleeve in front of the porch" width="190">
  <img src="docs/board.jpg" alt="Tonight's board, with faces and frames beside the names" width="190">
  <img src="docs/dawn.jpg" alt="Dawn: the riot officer standing on the porch in the morning light" width="190">
  <img src="docs/room.jpg" alt="Camera mode: a zombie standing in a room behind the player's gun" width="190">
</p>

The names in these pictures are made up, and the room is a stand-in for a phone camera.

## The game

- There is one night a day, and every player gets the same dead at the same moments. It takes about four minutes.
- Drag to look, tap to shoot. On the street a pad on the left steps you aside from a bite. The street gets busier each hour until dawn.
- Play on the street, or choose **My room** and the dead come at you through your own camera. Turn the phone to look. A browser can't find floors or furniture the way the phone app does, so this is simpler than the app's AR. Where the browser gives no camera, the street is always there.
- Runners, crawlers, soldiers, and screamers that call the others until you shoot them. Dinesh Karki, Patient Zero, comes last. Two grenades, and a third at 2 AM.
- After each of the first four hours you take one of three finds: a longer magazine, boards for the door, barbed wire and so on. Everybody is offered the same ones.
- Each night has a twist, such as a power cut or a hard frost, and three goals. Goals earn medals, and medals unlock torch colours. All of it is free and kept on the phone.
- Three headshots in a row fill the magazine.
- Seven houses on the street open, with a home, a shop or a clinic behind the door. Search the furniture for bandages, grenades, boards and sixteen keepsakes.
- The story is played as films by the game's own characters. Whoever speaks is seen where they are: Mira and Suraj in the locked science lab, Asha in the clinic, you in the street. Lips follow each recording, eyes blink, hands move, and a touch goes to the next line.
- A radar shows the dead, the living, supplies and where to go. Touch it for a map of the whole town.
- Two roads to explore. Lanes between the houses lead to the back road, with a fuel station, market, shop, playground and field station.
- Three times a night somebody knocks. The living knock three times and you can see their breath. The dead miscount, or stand there without breathing. Open, or stay silent.
- After the third hour the lights go out and something listens. The way through is to take your hands off the screen.
- If you fall, you walk through other players' games that night as one of the dead, with your Pi username and last words over your head.
- After you fall, the story goes on from the other side. You walk the street as one of the dead, find three things from your life, keep out of the torches, and try to knock on your own door exactly three times. There are four endings.
- An antidote brings a fallen player back and gives them the night again.
- You choose who you are: the neighbour, a gardener, a woodcutter, a builder, a paramedic, a riot officer or a firefighter. Each is better at one thing and worse at another. You play in third person, on the porch, the street, inside the houses and in camera mode, and a switch on screen goes to first person. At dawn the camera turns to your survivor. If you fall, other players meet you as that person, turned.
- Up to twelve friends guard your street. You see how each other's night went and can bring each other back, and a newcomer's first counted night earns both an antidote.
- Play with others online: up to four people share a street, as the living or the dead, for rounds of two and a half minutes. Bitten players turn and hunt for the other side. The computer plays whoever is missing. The seven houses open here too, each with something worth finding, but nobody can hide in one for long. Meet anybody, or only the friends who guard your street.
- Sheru, a dog, walks the street with you, warns you, and once each hour pulls one of the dead off your porch.
- Rounds are limited: what is in your pocket, one box after each hour, and what you find outside. Out of rounds, the gun is still a hammer.

## What Pi is for

| Pi feature | Where |
| --- | --- |
| Pi sign-in | The username over your head, on the board and at other players' doors. The server checks it with Pi |
| Survivors | Six, from 4 to 12 π, shown alive in 3D before you buy. Each can also be earned by surviving nights and tried for nothing on the street |
| Sheru | The dog, 15 π or twenty dawns |
| Faces and frames | Eight faces and three frames, from 2 to 5 π, shown beside your health, on the board, and over your head in other players' games. Looks only |
| Guns | Five, from 4 to 12 π. Each can also be earned by surviving nights, and practice lets anybody try them |
| Bags | Seven sets of survivors, guns, looks and antidotes, each cheaper than its parts |
| Finishes | Seven, from 3 to 7 π, looks only |
| Help | An antidote (1 π), five of them (4 π), one more counted try at tonight (1 π), and the 30-night watch (12 π), which never renews by itself |
| Pi ad network | One antidote a night for a rewarded advert, checked with Pi before it is given. Hidden until Pi approves the app for adverts |
| Pi adverts between nights | Full screen, at most after every third night, never for anybody who has bought something |
| Pi Notification Center | A friend fell, somebody brought you back, a friend joined, and one reminder a day while a streak is at risk. Off until the player asks. Pi limits a new app to 20 receivers until it approves more |
| Pi share sheet | Inviting friends, and asking them to bring you back before dawn |
| PiNet | `/pinet/meta` and page tags supply the title, text and picture. `/with/CODE`, `/fallen`, `/board`, `/friends`, `/shop`, `/online` and `/story` open those screens |

Players also earn an antidote for every third night survived in a row. A whole round with others gives one piece of an antidote, once a night and whoever wins, and three pieces make one. The game never pays out Pi, online play costs nothing and has no Pi prize, and there are no wagers or random boxes. Prices are in `public/js/rules.js`.

## Try it

```
node dev.js     # http://localhost:4400, practice nights, data kept in memory
npm test
```

Node 22 or newer, with nothing to install. `npx --yes esbuild --version && node preview/build.js` builds a preview in `preview/out` with made-up players and pretend payments.

## How it is built

| Path | What it does |
| --- | --- |
| `public/js/rules.js` | The night, the visitors, the score and what counts as impossible. The browser and the server share it |
| `public/js/night.js` | Runs a night: fighting, knocks, the quiet hour, dawn |
| `public/js/walk.js`, `town.js` | Going outside: walking, what blocks the way, the dead that roam and hear you, things to find |
| `public/js/story.js` | Five chapters, one a night, seven choices and five endings. Kept on the player's phone |
| `public/js/models.js` | Loads the packed bodies and plays motion clips on them |
| `public/js/talkie.js`, `film.js`, `face.js`, `lips.js` | The director that turns lines into shots, the camera, and faces that speak |
| `public/js/radar.js`, `quarter.js` | The radar and town map, and what stops you on the back road |
| `public/js/surface.js`, `air.js`, `lens.js` | How things look: roughness and wet on every surface, shade where things meet, light in the mist, glow and film colour |
| `public/js/particles.js`, `marks.js` | Sparks, blood, smoke, splashes and dust in one draw call, and what bullets leave behind |
| `public/js/world.js`, `gun.js`, `room.js`, `sound.js` | Street and sky, pistol and hands, camera mode, and sound made in code |
| `public/voice/`, `said.js` | The story's voices and which line each one says |
| `art/` | The Blender scripts that make everything in `public/models` |
| `public/js/afterwards.js`, `public/js/undead.js` | The walk after you fall: its words and rules, and the scene |
| `public/js/shop.js` | The shop's four shelves |
| `public/js/friends.js`, `links.js`, `server/friends.js` | Friends, invitations, addresses that open a screen, and messages |
| `public/js/arena.js`, `wire.js` | A round with others: the rules, and the notes between phones |
| `public/js/online.js`, `together.js` | The shared street as you see it; the terms and the choice of side |
| `public/js/net.js` | Pi sign-in, payments, adverts and sharing |
| `server/app.js` | Every rule that matters: who you are, prices, delivery, streaks, cures |
| `server/store-supabase.js`, `db/schema.sql` | Storage. Players' browsers have no access to the tables |

The server works out every score again and refuses nights that could not have happened. A payment is matched on player, price and product before approval, and its goods are handed over once even if Pi repeats the call. Two people curing the same player at once costs one antidote, not two.

Online play has no referee in the middle: each phone decides about its own player and one of them moves the computer's. An altered copy could cheat or use a false name, which is another reason why nothing of value hangs on a round. Supabase's free plan carries 100 messages a second, enough for a few streets at once.

A determined cheater can still send a believable result. The leaderboard has no prize for that reason.

## Put it online

1. **Pi:** in the Developer Web Console, register the app twice, once for Testnet and once for Mainnet. Join Pi Next under the Hackathon tab. Every team member has to join.
2. **Supabase:** make a project and run `db/schema.sql` in the SQL editor.
3. **Vercel:** import this repository with the root directory set to `pi-web`. The address must not start with "pi". Add these environment variables:

| Name | Value |
| --- | --- |
| `PI_API_KEY` | From the Pi console. Testnet and Mainnet have different keys |
| `PI_VALIDATION_KEY` | The domain key from the Pi console. It is served at `/validation-key.txt` |
| `SUPABASE_URL` | Supabase > Project settings > API |
| `SUPABASE_SECRET_KEY` | The secret key from the same page. Never the publishable one |
| `SUPABASE_PUBLISHABLE_KEY` | Optional. Switches online play on. This one is meant to be public and can read no table |
| `SESSION_SECRET` | Optional, 32 or more random characters. Without it the server derives one from its keys |
| `PINET_URL` | Optional. The game's PiNet address, used in invitations so they also open outside Pi Browser |
| `SITE_URL` | Optional. Without it the server uses the address Vercel gives the project |

`/api/setup` lists the names of any settings still missing, and says whether Pi accepts `PI_API_KEY`. `vercel.json` calls `/api/remind` once a day for the streak reminder.

4. **Pi:** enter the address, validate the domain, connect the app wallet, choose a PiNet subdomain and set the logo. Privacy policy: `/privacy.html`. Terms: `/terms.html`.
5. Open the app in Pi Browser, sign in, and buy one antidote on Testnet. The Pi console needs a user payment before Mainnet.

Use a separate Vercel project for Testnet and Mainnet, and separate tables, so test payments never unlock real goods. Either give Mainnet its own Supabase project, or run `db/mainnet.sql` in the same one and set `DB_SCHEMA` to `mainnet` on the Mainnet site.

## Pi Next entry

Final submissions close on 5 January 2027 at 11:59 PM Pacific (6 January, 07:59 in the UK). The entry has to be a Mainnet app. Checked against the [Pi Next page](https://minepi.com/pi-next/), the Mainnet listing requirements, the trademark guidelines and the developer terms on 28 December 2026:

| Rule | How the game meets it |
| --- | --- |
| Pi sign-in only | There is no other login |
| Pi payments only | Everything for sale is priced in Pi. No tokens, cash, wagers or payouts |
| Only the data the game needs | Pi username and app id. No name, email or phone |
| Names are not shared without consent | Players are "A pioneer" to others until they say yes |
| No sending players elsewhere | Every link stays inside the game |
| Trademarks | No "Pi" in the name or address, no Pi logo or colours, and a notice in the game and terms |
| Accepting the terms | Before the first shared street a player reads the terms to the end and ticks both lines. The server keeps the version and the day, and refuses online play without them |
| No gambling | No stake, no Pi prize and no Pi loot. Online rewards do not depend on who wins and cannot leave the game |
| PiNet | Playable without signing in, with a link preview at `/pinet/meta` |
| Privacy policy, English name and description | `/privacy.html`, `/pinet/meta` |

Still to do by hand:

- [ ] Registered under the Hackathon tab, every team member
- [ ] Testnet payment made from a phone
- [x] Identity check (KYC) done
- [ ] Mainnet app with its own address, domain key and wallet
- [ ] PiNet subdomain
- [ ] Logo and preview images uploaded (`public/img/icon-512.png`, `docs/`)
- [ ] Public demo video, three minutes at most
- [ ] Team member list

A demo video that covers what the rules ask for:

| Time | Show |
| --- | --- |
| 0:00 | Three knocks on a black screen. Peephole opens |
| 0:10 | What it is, and who it is for: pioneers with four minutes a day and an ordinary phone |
| 0:25 | Signing in with Pi |
| 0:35 | The fight, then a named player walking up |
| 1:05 | A knock. Count aloud, look for breath, choose |
| 1:30 | The quiet hour, hands off the phone |
| 1:50 | Falling, choosing last words |
| 2:05 | A second phone meets you as one of the dead and pays 1 π for the cure |
| 2:35 | You are back, and your streak is alive |
| 2:50 | Title and address |

## Licences

- Zombie girl, soldier and zombie motion: Adobe Mixamo.
- Townspeople, the survivors, Sheru, Mira, Suraj, Asha, Dinesh and their motion: Microsoft Rocketbox, MIT (`public/vendor/rocketbox-LICENSE.txt`).
- PT-9M pistol: NZ Bullet Studio, bought from the Unity Asset Store.
- Hands: made from MakeHuman's body, CC0.
- Street: made for this game.
- Voices: made with Kokoro, Apache 2.0.

Mixamo and Asset Store files may be used inside a game but not handed out as files. The web versions are cut down and packed in the game's own format, and this public repository also holds the originals, which is worth fixing.

three.js is MIT (`public/vendor/three-LICENSE.txt`). Oswald and Barlow Condensed are under the SIL Open Font Licence (`public/fonts/OFL.txt`).
