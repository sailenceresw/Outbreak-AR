# Crash and play reports

The game runs without any of this. Reports switch themselves on when Firebase is in the project, and only for players who said yes after level 1.

## Set up

Outbreak > Store setup in the Unity menu shows what is done and what is missing.

1. In the Firebase console make a project, turn on Google Analytics, and add an Android app with the package name `com.manishbishwokarma.outbreakar`.
2. Download `google-services.json` and put it in `Assets`.
3. Download the Firebase Unity SDK. Import `FirebaseAnalytics.unitypackage` and `FirebaseCrashlytics.unitypackage` with Assets > Import Package > Custom Package. Nothing else is needed.
4. If a window offers to resolve Android libraries, accept.
5. For readable crash reports, set Debug Symbols in the Android build settings, then after each build: `firebase crashlytics:symbols:upload --app=YOUR_FIREBASE_APP_ID path/to/symbols`

## What is sent

| Event | Details | What it answers |
| --- | --- | --- |
| `scan_start`, `scan_done` | first time or not, seconds, floor found | Do people get through the room scan? |
| `first_kill` | seconds since the scan began | Is the first zombie soon enough? |
| `level_start` | level, retry | How far do people get? |
| `level_end` | level, won, seconds, progress, health | Where do they die, and how close was it? |
| `night_end` | opened the door, nature, times hunted | Does Night 1 land? |
| `drawn_lighter` | step, phone model | Which phones struggle? |
| `reward_ad`, `full_ad` | place, watched, level | Which offers are worth having? |
| `bought` | product | What sells? |

Level 0 means a fight outside the story.

People who leave before answering are not counted, because nothing may be sent without a yes. Google Play Console shows installs, uninstalls and crashes without this.

## Three numbers to watch

- `scan_done` out of `scan_start`, first time only. Under 80% means the scan is losing people.
- `first_kill` seconds. Aim for under 30.
- For each level, wins out of starts. A level far below its neighbours is too hard.

These are targets to start from, not measured results.
