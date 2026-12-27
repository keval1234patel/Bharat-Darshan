# Bharat Darshan

A calm running journey across India for children, made in Unity 6.6 (URP). ("Bharat Darshan" means "seeing India".) Pick one of 10 big cities to start from, then run along real national highways. At every big city the road splits in two, and the lane you are in decides where you go next. There are no obstacles: the trip goes on until you tap END TRIP. Real town names, states, famous places and distances come from OpenStreetMap, with cards, quizzes, treasures and 3D landmarks along the way.

## How to open and play

1. In Unity Hub, click **Add → Add project from disk** and choose this folder.
2. Open it with **Unity 6.6 (6000.6.10f1)**.
3. The first time the project opens, the game builds itself: textures, materials, lighting and the scene. This takes about a minute.
4. Open `Assets/_Game/Scenes/Main.unity` and press **Play**.

If anything looks wrong, run **Bharat Darshan → Build Game** from the top menu to rebuild everything.

**On an Android phone:** connect the phone by USB with USB debugging on, run **Bharat Darshan → Build Android APK**, then install `Builds/Android/BharatDarshan.apk` (for example with `adb install -r`).

## Controls

| Action | Keyboard | Touch |
|---|---|---|
| Pick starting city (start screen) | click the city name for the list, or ← → | Tap the city name for the list, swipe, or tap the ← → buttons |
| Start | Space, Enter | Tap |
| Pick a road at a split | be in the left or right lane | same |
| Change lane | ← → or A / D | Swipe left / right |
| Jump | ↑, W or Space | Swipe up |
| Slide | ↓ or S (in air: fast drop) | Swipe down |
| Close a notification card | - | Swipe the card up |
| Pause / end the trip | Esc or P (END TRIP on the pause screen) | Pause button (END TRIP on the pause screen) |

## The journey

- **Starting cities:** Delhi, Jaipur, Lucknow, Ahmedabad, Mumbai, Nagpur, Hyderabad, Bengaluru, Chennai, Kolkata (picked on the start screen, remembered). The network has 20 cities and 32 real highways (NH44, NH48, NH19, NH16 ...) and covers 17 states.
- **Road splits:** when you get close to a big city, an overhead green gantry shows the two choices (e.g. "← BHOPAL | NAGPUR →", with highway and km). The road then splits in two, with a striped divider in the middle lane. Being in the **left lane** takes the left road, the **right lane** the right road. A prompt at the top shows which one you are on, and a banner confirms it ("HEADING TO NAGPUR"). The road you just came along is never offered, and cities you have not visited yet come first. There are no obstacles just before a split. Each branch starts straight ahead and bends away gently over 40 m, like a real road split; the runner follows that bend exactly (always staying in their lane), and the chosen branch becomes the road ahead.
- **13 game meters = 1 real km.**
- **HUD:** km travelled, the next town and its distance, and a progress bar for the current road (from city to city). A banner appears for every town passed: blue for big cities, and green when you enter a new state.
- **Notification cards stay up longer** (banner 5 s, city card 9 s, famous place / river / treasure card 11 s, state card 14 s) so there is time to read them. **Swipe a card up to close it** sooner: a swipe up that starts on a card closes it instead of jumping. Each card has a small grab bar at its bottom edge as a hint.
- **Mini-map** (bottom left, north up): India's road network with city names, like a car's navigation screen. It follows the runner and zooms smoothly to fit the city ahead (and both choices when a split is coming). Roads you have run are blue with a white edge, the two choices at a coming split are yellow, the start city is green, the city ahead red, and a blue arrow shows the runner and its direction. Above it is the road's compass direction ("HEADING NORTH-WEST").
- **Turns:** the road bends left and right ahead of the runner, following the real road's turns. Only the picture bends: the lanes stay straight, so controls and fairness never change.
- **Roadside boards** with real OpenStreetMap names:
  - green town boards ("WELCOME · STATE"),
  - brown tourist boards for famous places (temples, forts, palaces, mosques, city areas, rivers), with the distance and side ("TEMPLE · 3 km →"),
  - green distance boards every 50 km.
- **End of a trip:** there are no obstacles, so a trip only ends when the player taps **END TRIP** on the pause screen. The "TRIP COMPLETE!" card shows the place, state, km and the cities of the trip, saves the best distance, and offers **PLAY AGAIN**. (The crash card with **CONTINUE ▶ WATCH AD** is still in the code, but nothing can cause a crash any more.)
- **Big cities:** reaching one shows a large blue "WELCOME TO JAIPUR" card at the top, with its state and one short, interesting fact about the city (in `india_facts.json`).
- **Famous places:** passing a truly famous place (Taj Mahal, Red Fort, Charminar, Howrah Bridge, big rivers like the Ganga ...) slides down a card with one short fact. Only the 36 places in `Resources/Data/famous_places.json` do this (edit that file to add more or change the facts). They stay rare: at least a minute apart (two before a river), once per run, and never on top of the road choice, the city card or a lane warning.
- **Coins:** gold coins lie in lines along open lanes and in arcs over jump barriers. Run through them to collect ("● 25" at the top). Coins are kept between runs on the phone.
- **Sound:** an upbeat electronic running track (140 BPM: punchy kick, claps, pumping octave bass, sparkling arpeggio and a catchy lead, chords C-G-Am-F) and sound effects for jumping, sliding, coins (quick coins ring higher and higher), points, crashes, the shield, warnings, city and famous-place cards and the shop. Autos, tempos and riding bikes have their own engine sound that you hear as you pass them, and some honk. After a crash the music and engines stop and a "disappointed" sad-trombone tune plays; the music returns on a continue or a new run. Everything is made by code (no sound files); MUSIC (background music) and SOUND (effects, engines, horns) switches are on the start and pause screens. *Bharat Darshan > Export Sounds (wav)* saves them all to `Previews/Audio` to listen on the PC.
- **Shop:** tap "SHOP" on the start screen. Spend coins on runner looks (vest, shorts and shoe colours, 400–2,500 coins) or on boosts used on your next run: **Shield** (survive one crash, 300) and **Coin Magnet** (pulls in nearby coins from every lane, 500). No real money.
- **Learn about India:**
  - **State cards:** entering a new state (and the start state) shows a green "WELCOME TO GUJARAT" card with the local hello, the capital, a famous food, dance and festival, and one fun fact (16 states, in `Resources/Data/india_facts.json`).
  - **Road quiz:** at a road split a yellow quiz box asks a question (for example "Where is the Taj Mahal?") with the two cities as buttons. **Tap the answer**: the right one gives +20 coins and turns green, a wrong one turns red, and the answer sentence is shown. Answering is separate from the road: your lane still picks the road, so you can answer right and still go the other way. An unanswered question shows its answer on the "HEADING TO" banner.
  - **Rivers and bridges:** where the real road crosses a river (Narmada, Godavari, Krishna, Ganga ...) the runner crosses a bridge with water, railings, lamps, piers and boats, and a "RIVER CROSSING" card names the river with a short fact. 27 rivers have their own fact; smaller rivers get one of a few general river facts (`rivers` and `riverFallbacks` in `india_facts.json`). Big rivers get longer bridges.
  - **MY INDIA** (green button on the start screen): a book with three pages: **MAP** (India with your visited cities in green and the states you have seen), **PASSPORT** (a stamp for each of the 20 cities you have reached) and **POSTCARDS** (every famous place you have passed, with its fact). Kept on the phone between runs.
- **Treasures:** every state has its own treasure (a kite in Gujarat, a blue pot in Rajasthan, pearls in Telangana, poha in Madhya Pradesh ...). One floats over the road about every 25 seconds, glowing in a gold ring: run through it to catch it. A new one shows a card with a fact and goes into the **TREASURES** page of MY INDIA (tap a tile to read its fact again); one already found gives +10 coins. Edit `Resources/Data/treasures.json` to change them.
- **Speed rush:** every treasure caught gives a **SPEED RUSH!**: the runner speeds up smoothly to 60 % faster, holds it for 5 seconds, then eases back to normal over 2.5 seconds (a whoosh plays and "SPEED RUSH!" floats up). Catching another treasure during a rush starts it again. Tuned at the top of the speed rush section in `GameManager`.
- **Missions:** tap **MISSIONS** on the start screen. Three missions are always active (e.g. "Collect 60 coins in one run", "Cross 4 river bridges", "Pick the right road in 2 quizzes"). Finishing one pays coins at once, shows "MISSION COMPLETE!", and brings a new, slightly bigger mission. (The old "jump over obstacles" mission is no longer given; a saved one is swapped for a new mission.)
- **Explore only:** the game is now a calm journey with no obstacles at all (10 → 17 m/s), just coins, treasures, cards and quizzes. The Easy / Normal / Hard buttons are gone; their settings and the obstacle code are still in the project (`DifficultyPrefs.SavedMode` always returns Explorer, so a mode saved by an older version is ignored).
- **Regional scenery:** the countryside changes with the state: **desert** in Rajasthan (sand, dunes, khejri trees, cactus, camels), **tropical** in the south and east (coconut palms, banana plants), **forest** in Madhya Pradesh, Chhattisgarh and Jharkhand (thick tree lines, hills), **Deccan** in Maharashtra, Telangana and Gujarat (granite boulders), and **plains** elsewhere (with yellow mustard fields). See `ScenicRegion.cs`.
- **3D landmarks:** 27 famous places have a 3D model built in code beside the road, a little after their brown board (Taj Mahal, Red Fort, Qutub Minar, Charminar, forts, temples, stupa, stepwell, Howrah Bridge, a dam, a statue ...). A place that is really some km away stands far out on the horizon. The model and colours are set by `model`, `color` and `accent` in `famous_places.json`; 16 model types are in `LandmarkBuilder.cs`.
- **Best scores:** each starting city has its own best (furthest km and place).

> **Ads:** the ad is a **placeholder** (a 5-second "Your ad here" screen) in `GameUI.Continue.cs`. To earn money, add a real ad SDK (e.g. Unity LevelPlay or Google AdMob) with your own ad-unit IDs and call it from `ShowRewardedAd`. Because the game is for children, use the SDK's child-directed (COPPA / Google Play Families) settings, with no personalised ads.

## Gameplay

- **Runner:** an athletic character animated entirely in code: sprint cycle, jump, slide, crash, stumble and lean into lane changes.
- **Endless highway:** 30 m sections are built ahead and removed behind. The world is regularly moved back to the origin, so the game stays smooth after any distance.
- **Indian highway scenery:** red-soil shoulders, crop fields with earthen ridges, toddy palms, roadside trees with white-and-red painted trunks, electricity poles and hoardings. Near every real town on the route the roadside fills up: painted houses with sunshades and black water tanks, shops with shutters, Hindi-style sign boards and snack packets, half-built brick houses, dhabas with charpai cots, and parked autos and bikes. Big cities are busier than villages. Houses get lived-in details: AC units, dirt stains at the bottom of walls, rooftop stair rooms, dish antennas, washing lines and potted plants. Shops have a raised step with crates of fruit, sacks and stools out front and snack strips hanging at the door.
- **Obstacles (switched off; the game is explore-only now):** jump barriers, slide under scaffolding and festival banners on bamboo poles, and dodge parked auto-rickshaws, tempos and a riding motorbike (a rider moving forward slower than you, so you catch up and pass him).
- **Always a way through:** at least one lane in every row is completely empty, and it is never more than one lane change away from the empty lane of the row before. Gaps are measured in seconds, so they stay fair at any speed.
- **Sudden obstacles,** always in front of the runner, each with a warning and a red **!** lane alert:
  - **Oncoming auto-rickshaw** (change lane): its headlight flashes first.
  - **Pop-up blocker** (jump): amber lamps flash first.
  - **Barrier gate** (slide): red lamps flash first.
- **Difficulty modes (no longer shown; every run uses Explorer: 10 → 17 m/s, no obstacles):**

  | | Easy | Normal | Hard |
  |---|---|---|---|
  | Speed (start → top, m/s) | 9 → 18 | 11 → 26 | 13 → 31 |
  | Space between rows | +30 % | normal | −12 % (never below the 0.8 s fairness minimum) |
  | 2-lane rows | about half as often | normal | +30 % |
  | Sudden obstacles | 40 % fewer | normal | 50 % more |
  | Sudden warnings | 35 % earlier | normal | 20 % later |

- **Look:** URP with HDR, soft shadows, ACES tone mapping, bloom, a golden-hour sky, distance haze and procedurally painted textures.
- **Day and night:** while running, the golden day turns into an orange evening, a blue night (house windows glow, stars and a moon come out) and a pink dawn, then day again (about 3½ minutes in all; day is the longest part). It is never too dark to see the road. Built by `DayNightCycle`.
- **City card:** "WELCOME TO" shows the city's fact and what it is famous for (its famous places and food), and the voice reads both. Then its famous things follow one by one as "FAMOUS IN <CITY>" cards (2 per city, india_facts.json).
- **Famous towns:** about 100 well-known towns on the roads (Surat, Anand, Mathura, Nashik, Guntur, Cuttack ...) show what they are famous for after their banner (Resources/Data/town_facts.json, read by Journey/TownFacts). Small villages have no card.
- **Start-up:** no engine logo; the app opens on its own icon and name (GameUI.Splash), which fade into the start screen.
- **Waiting at a split:** a runner still in the middle lane slows down and stands before the divider until the player swipes left or right, or taps a road's name on the "choose your road" panel; the voice asks "Which way?". No crash.
- **Animals:** small herds (2 to 6, with a young one in bigger groups) of cows, peacocks, camels, elephants, spotted deer and langur monkeys stand in the fields beside the road (never in towns), picked by the countryside: camels in the desert, elephants in tropical and forest country, deer in forests. Passing one shows an "ANIMAL SPOTTED" card with a fact (once per kind per run) and adds it to MY INDIA.
- **Spoken facts:** the phone reads the cards out loud (city, state, famous place, river, treasure, animal, quiz question and answer, new badge) with Android's own text-to-speech voice (Indian English). Sentences wait in a queue, so one card never cuts off another; swiping a card away skips only its words; pausing or ending the trip stops the voice. While the voice talks, the music and sounds drop to 30 %. Switch it with **VOICE ON/OFF** (start screen and pause screen). The editor and PC stay silent.
- **Badges:** 14 travel badges (Explorer, City Hopper, River Crosser, Night Runner, Animal Spotter, Treasure Hunter, Quiz Star, Traveller, Postcard Collector, Wildlife Friend, Long Road (1000 km in all), Passport Pro, Treasure Master, Grand Tour). A new one shows a "NEW BADGE!" banner; the BADGES page of MY INDIA shows a gold star for each badge earned and "3/5" progress on the others. Saved on the phone (`Badges`).

## Route data (OpenStreetMap)

- `Tools/RouteData/build_network.py` lists the cities (`CITIES`) and highways (`ROADS`, with waypoints). It downloads towns, villages, states, famous places and river crossings from OpenStreetMap (Overpass API) and writes `Assets/_Game/Resources/Data/india_network.json` (about 160 KB: 471 towns, 554 famous places). It uses helpers from `build_routes.py`. **The game reads this file offline; players never need internet.**
- Run `python build_network.py` (full download; this can take hours when the public servers are busy). `--quick` gives each download one short try within a 25-minute budget. `--offline` uses only what is already cached. In quick/offline mode, missing famous places are taken from cached downloads of nearby roads, and missing states from the nearest known town. Downloads are cached in `Tools/RouteData/raw/`.
- Every city must have at least 2 roads (the script checks this), so a run can never get stuck.
- **Real road distances:** after build_network.py, run `python real_road_km.py`. It fetches each highway's real driving path from the OpenStreetMap routing service (OSRM, cached in `raw/osrm_*.json`), removes detours into waypoint town centres, and re-measures every town's km along the real road (landmarks move with the towns around them). It always starts from the saved original (`raw/india_network_before_real_km.json`), so it can be run again safely; `--offline` uses only cached paths.
- **Credit (required by the data licence, ODbL):** "Map data © OpenStreetMap contributors" is shown on the start screen. Keep it there.
- **Outline of India (MY INDIA map):** `Tools/RouteData/build_outline.py` makes `Assets/_Game/Resources/Data/india_outline.json` from Natural Earth's "India point of view" boundary (public domain, downloaded once into `raw/`). It is India's **official boundary**: all of Jammu and Kashmir and Ladakh (including Gilgit-Baltistan and Aksai Chin), plus the Andaman and Nicobar Islands and Lakshadweep. Maps shown in India must use this boundary, so never swap in a "world view" outline. The script keeps every city of `india_network.json` inside the outline and cuts the shapes into triangles for the map's colour fill. Run it again after adding a city near the coast or a border.

## Project layout

```
Assets/_Game/
  Scripts/Core/          GameManager (state, speed, modes), DifficultyMode, WorldShift (keeps positions precise), Shop (coins, looks, boosts),
                         IndiaProgress (cities, states, postcards, treasures, animals and counters, saved on the phone),
                         Badges (the 14 travel badges and which are earned),
                         Missions (three active missions, rewards, saved on the phone)
  Scripts/Journey/       JourneyManager (legs, road splits, km, towns, best scores), RouteDatabase (reads the network file),
                         JourneyLeg (one road in driving order), RouteGeometry (road shape: map position, heading, turns),
                         FamousPlaces (famous place facts), IndiaFacts (state facts and city quiz questions),
                         Treasures (one treasure per state)
  Scripts/Input/         PlayerInputReader (keyboard, swipe, tap)
  Scripts/Audio/         GameAudio (music, effects, settings), MusicComposer, SoundEffects, SoundSynth, VehicleSound (engines, horns),
                         Speech (reads facts out loud with Android text-to-speech)
  Scripts/Player/        PlayerController, RunnerRig (body), RunnerAnimator (procedural animation), RunnerOutfit (shop colours)
  Scripts/World/         TrackManager, TrackChunk, HighwayBuilder (road, fields, trees), IndianBuildings (houses, shops, dhabas),
                         IndianVehicles (auto, tempo, bikes), ObstacleSpawner, ObstacleFactory, WorldTheme,
                         CurvedWorld (bends the road for turns), RoadsideSigns (town and tourist boards),
                         ForkScenery (road split, gantry sign, divider), Coin (pickups), RidingBike (moving motorbike),
                         BridgeBuilder (river bridges: deck, railings, water, banks, piers, boats),
                         Treasure (floating treasure: 13 shapes built in code, caught like a coin),
                         ScenicRegion + HighwayBuilder.Regions (desert, tropical, forest, Deccan, plains countryside),
                         LandmarkBuilder (3D famous places: Taj, fort, minar, temple, stupa, bridge ... built in code),
                         AnimalBuilder (cows, peacocks, camels, elephants, deer, monkeys built in code; their names and facts),
                         DayNightCycle (day, evening, night, dawn: light, sky, haze, glowing windows, stars and moon)
  Scripts/World/Sudden/  SuddenObstacle (base + timings), OncomingVehicle, PopUpBlocker, SwingGate, SuddenObstacleFactory
  Scripts/CameraSystem/  CameraRig (start close-up, chase view, speed FOV, shake)
  Scripts/UI/            GameUI (HUD, start, pause, crash card), GameUI.Journey (city picker, next town, split prompt, banners),
                         GameUI.Continue (continue button, placeholder ad), GameUI.Points (points counter, "+1"), GameUI.Famous (famous place cards),
                         GameUI.Shop (shop panel, coin counter, boost chips), GameUI.Sound (music/sound/voice switches),
                         GameUI.Badges (animal cards, badge banners, BADGES page),
                         GameUI.Explore (state cards, road quiz, river card), GameUI.Notifications (swipe up to close cards), GameUI.India (MY INDIA book: map, passport, postcards, treasures),
                         GameUI.Treasures (treasure card, TREASURES page), GameUI.Missions (missions button, card, banners),
                         RouteMapGraphic (mini-map), IndiaMapGraphic (India map in the book)
  Scripts/Util/          MeshBuilder, SweepMesh (geometry generation)
  Resources/Data/        india_network.json (cities and roads), famous_places.json (famous place facts),
                         india_facts.json (state facts, city quiz questions and facts, river facts), treasures.json (one treasure per state)
  Editor/                GameBuilder (one-click setup), AndroidBuilder (phone build), TextureGenerator, AudioExporter (sounds to wav),
                         IconGenerator (paints the app icon: sunset over hills, birds, fields and the road; menu Bharat Darshan > Make App Icon),
                         AndroidManifestPatch (lets the app find the phone's text-to-speech voice on Android 11+)
  Art/Icon/              AppIcon.png (normal icon) and AppIconAdaptive.png (Android adaptive icon), made by IconGenerator
  Shaders/               CurvedLit (URP Lit that bends), CurvedText (board lettering)
  Settings/              URP assets, post-processing, WorldTheme (all materials)
Tools/RouteData/         build_network.py (makes the network data), build_routes.py (helpers), build_outline.py (India's outline)
```

## Tuning

Most values have tooltips in the Inspector:

- **Game** object:
  - `GameManager`: Easy / Normal / Hard settings.
  - `JourneyManager`: meters per real km.
- **Track** object (`ObstacleSpawner`): gaps, lanes blocked, obstacle mix, sudden obstacles and their warning times.
- **Player** object (`PlayerController`): jump height, gravity, slide time, lane change speed.
- **Main Camera** (`CameraRig`): chase view, field of view, shake.
- `Settings/WorldTheme`: swap any material to change the look.

## Next steps

- Next phase ideas: animals that walk and move, weather (monsoon rain), Hindi names once the text can be shaped.
- Replace the placeholder ad with a real ad SDK (see the Ads note above).
- Run `build_network.py` online again when the Overpass servers are quieter, to add more famous places to the north and east roads.
- More treasures for the states that have none yet.
- Then coins, the shop and power-ups, then sound, music and effects.
