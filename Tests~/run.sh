#!/usr/bin/env bash
# Compile the game's pure-logic scripts against small Unity stubs and run the tests.
# Needs mono (apt install mono-mcs mono-runtime). Unity ignores this folder (its name ends in ~).
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
tests="$root/Tests~"
out="$(mktemp -d)"

sources=("$tests/UnityStubs.cs" "$tests/TestRunner.cs" "$tests/LevelCatalogTests.cs" "$tests/GameProgressTests.cs"
         "$tests/RunPerksTests.cs" "$tests/StoryScriptTests.cs" "$root/Assets/Scripts/LevelCatalog.cs" "$root/Assets/Scripts/StoryScript.cs" "$root/Assets/Scripts/RunPerks.cs"
         "$root/Assets/Scripts/Arsenal.cs" "$root/Assets/Scripts/Game/Magazine.cs"
         "$tests/SalvageTests.cs" "$root/Assets/Scripts/Salvage.cs" "$root/Assets/Scripts/Inventory.cs"
         "$tests/FightLinesTests.cs" "$root/Assets/Scripts/FightLines.cs"
         "$tests/GunMotionTests.cs" "$root/Assets/Scripts/Game/GunMotion.cs"
         "$tests/StoryChoicesTests.cs" "$root/Assets/Scripts/StoryChoices.cs" "$tests/TrackTests.cs" "$root/Assets/Scripts/Track.cs" "$root/Assets/Scripts/Kits/Services/KitServices.cs" "$tests/DailyTests.cs" "$root/Assets/Scripts/DailyGift.cs" "$tests/FirstMinuteTests.cs" "$root/Assets/Scripts/QuickScan.cs" "$root/Assets/Scripts/QualityGovernor.cs" "$tests/LiveLinesTests.cs" "$root/Assets/Scripts/LiveLines.cs" "$tests/HoldTests.cs" "$root/Assets/Scripts/HoldAngle.cs" "$tests/StalkerTests.cs" "$root/Assets/Scripts/Night/StalkerMind.cs" "$tests/ThrillTests.cs" "$root/Assets/Scripts/Game/Thrill.cs" "$root/Assets/Scripts/LevelStars.cs" "$tests/MoneyTests.cs" "$root/Assets/Scripts/Money/Products.cs" "$root/Assets/Scripts/Money/AdRules.cs" "$tests/NightPassTests.cs" "$root/Assets/Scripts/Money/NightPass.cs" "$root/Assets/Scripts/GunFinish.cs" "$tests/InfectionTests.cs" "$root/Assets/Scripts/Game/Infection.cs" "$root/Assets/Scripts/FallenSelf.cs"
         "$tests/FairFightTests.cs" "$tests/ThumbAimTests.cs" "$tests/SpreadingRotTests.cs" "$tests/ThingTests.cs" "$tests/PartnerTests.cs" "$root/Assets/Scripts/Game/PartnerMind.cs" "$root/Assets/Scripts/Things/ThingKind.cs" "$root/Assets/Scripts/Things/ThingReader.cs" "$root/Assets/Scripts/Things/LookPace.cs" "$root/Assets/Scripts/Things/ThingMemory.cs" "$root/Assets/Scripts/Things/PictureFit.cs" "$root/Assets/Scripts/Things/SearchLoot.cs" "$root/Assets/Scripts/RotMap.cs" "$root/Assets/Scripts/WallRing.cs" "$root/Assets/Scripts/Game/ThumbAim.cs" "$root/Assets/Scripts/Game/SpawnFront.cs" "$root/Assets/Scripts/Game/ZombieGait.cs" "$root/Assets/Scripts/FloorGuess.cs" "$root/Assets/Scripts/WallGuard.cs")
# challenge codes arrive with the share feature; test them once the script exists
if [ -f "$root/Assets/Scripts/ShareChallenge.cs" ]; then
  sources+=("$tests/ShareChallengeTests.cs" "$root/Assets/Scripts/ShareChallenge.cs")
fi

mcs -nologo -warnaserror- -out:"$out/tests.exe" "${sources[@]}"
mono "$out/tests.exe"
