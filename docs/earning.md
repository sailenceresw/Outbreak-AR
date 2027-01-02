# Earning from Outbreak AR

The game is finished without any of this. Ads and purchases switch themselves on when their packages are installed, and every offer hides itself when there is nothing behind it.

## Try it now, without accounts

In the editor, press Play. For a phone, use Build > Android APK, test ads and shop. Both show pretend ads and a pretend shop. No money moves, and this never reaches a normal or Play Store build.

## Where the money comes from

| What | Where | Rule |
| --- | --- | --- |
| Reward ad: get up again | YOU DIED or YOU TURNED, on story levels, map sites and hunts | Once per attempt, only if the player taps it |
| Reward ad: double the supply | After clearing a map site or hunt | Once per fight |
| Reward ad: free crate, 150 SP | Shop, STORE | Three a day |
| Reward ad: double the daily gift | Welcome back screen | Once a day, and only when the bag has room for both |
| Full-screen ad | Between story levels, and when leaving a cleared site or hunt | Only after a win. Never before level 5 or in the first 4 fights, then at most one every 2 fights and 4 minutes |
| Outbreak Pro | Shop, STORE | One payment: no ads, rewards without watching, 50% more supply from sites and hunts, Black Gold finish |
| No Ads | Shop, STORE | One payment: no full-screen ads |
| Starter Pack | Shop, STORE | One payment: 1,500 SP, 2 Adrenaline Shots, Hazard finish |
| Night Pass | Shop, PASS | One payment for the second lane: 3 finishes, 4,000 SP and gear over 20 tiers. The first lane is free for everybody. No end date |
| Finish Pack | Shop, STORE | One payment: Old Bone, Ember and Midnight. Looks only |
| Supply Crate, 1,000 SP | Shop, STORE | Can be bought again. The exact amount is on the card |
| Supply Truck, 6,000 SP | Shop, STORE | The same, at a better rate |

There are no ads during a fight or a story scene, no banners over the camera, and no random boxes. The pacing is in `AdRules.cs`.

### The Night Pass

A tier is 500 XP, from the same fights and missions that raise the survivor level, so the whole pass takes 10,000 XP. Buying it late opens every tier already reached. What doesn't fit in the bag waits on the page. The rewards are in `NightPass.cs`, and a test keeps the store card in step with them.

The next pass needs a new product id, so the first one stays bought. Progress is saved on the phone: after a reinstall the pass itself comes back, but its tiers start again.

Outbreak > Store setup in the Unity menu lists every step below, what is already done, and does the ones a button can do.

## Set up purchases

1. Window > Package Manager > Unity Registry > In-App Purchasing > Install. Version 5 or newer.
2. In Google Play Console, create these products with exactly these ids:

| Id | Kind | Suggested price |
| --- | --- | --- |
| `outbreak_pro` | One-time, kept | £4.99 |
| `no_ads` | One-time, kept | £1.99 |
| `starter_pack` | One-time, kept | £1.99 |
| `night_pass` | One-time, kept | £3.99 |
| `finish_pack` | One-time, kept | £1.99 |
| `supply_small` | One-time, consumable | £0.99 |
| `supply_large` | One-time, consumable | £3.99 |

The game shows the store's own price in the player's currency.

3. Add yourself as a licence tester in Play Console before trying to buy. Purchases only work in a build installed through a Play test track.

## Set up ads

1. Make an AdMob account and add the app. Create one Rewarded and one Interstitial ad unit.
2. Edit > Project Settings > Package Manager, add a scoped registry: name `OpenUPM`, URL `https://package.openupm.com`, scope `com.google`.
3. Window > Package Manager > My Registries > Google Mobile Ads for Unity > Install.
4. Assets > Google Mobile Ads > Settings: paste your AdMob **app ID**. The build stops without it.
5. Paste the two **ad unit IDs** into `Assets/Scripts/Money/Services/AdUnits.cs`. While they are empty the game shows Google's test ads.
6. In AdMob, under Privacy and messaging, publish the European consent message. The game asks for consent once two levels are done, always before the first ad, and adds Ad choices to the settings where it is required.

Never tap your own real ads. Google closes accounts for it. Tester builds always use test ads.

## Before publishing

- Google Play needs a privacy policy page (`docs/privacy-policy.md` is written, and has to be put on a web address), the Data safety form (ads collect device identifiers), the "contains ads" box ticked, and an age rating.
- New apps must target Android 16 (API 36). The project already does.
- Store texts, forms, signing and the iPhone side are in [publishing.md](publishing.md).
- Purchases are checked by the phone's shop, not by a server. A server check is worth adding once there is money to protect.
