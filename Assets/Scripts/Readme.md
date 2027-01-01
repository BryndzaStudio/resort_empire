# Resort Empire — Game State & Save System

## Implemented systems

- `GameState.cs` — Stores coins, energy, resort value, buildings and worker count.
- `BuildingState.cs` — Stores each building's type, level and active flag.
- `GameManager.cs` — Initializes a new game or loads an existing save.
- `GameConfig.cs` — Configures starting coins and energy through a ScriptableObject asset (BRYN-9).
- `SaveSystem.cs` — Saves and loads game data using JSON.
- `GameStateTester.cs` — Temporary script for testing game-state functionality.

## Debug controls

These controls work while the game is running in Unity Play mode, provided the `GameStateTester` component is attached to an active GameObject.

| Key | Action                                            |
| --- | ------------------------------------------------- |
| C   | Add 100 coins                                     |
| E   | Remove 10 energy                                  |
| S   | Save the current game state                       |
| N   | Add one completed wave (temporary, BRYN-26)       |
| W   | Transfer one worker to another building with a free worker slot |
| F8  | Enable upgrade testing, unlock all buildings and disable saving until Play Mode ends |
| F9  | Enable the same test mode and set all buildings to level 5 |
| X   | After F8 or F9, add 50 XP for testing reputation unlocks |
| V   | After F8 or F9, cycle to the next unlocked VIP invitation, including after accepting a visit |
| M   | After F8 or F9, add 10 test materials for VIP requests |
| L   | Cycle building levels through 1–3, or 1–5 in upgrade test mode |
| F   | Toggle between normal speed and 10× speed |
| R   | Trigger a Sudden rush now in the running wave (BRYN-56/57) |
| 1 / 2 / 3 | Preview the small boat, passenger boat or yacht at the pier between waves |
| T | Play or restart the selected boat's arrival, disembarkation and departure |
| 0 | End the boat preview and restore Start Wave |
| P   | Print game state, materials, staffing, next worker price, current VIP guest and invitation decision |

Click inside the Game view before using the controls.

## Saving and loading

- On first launch, coins and energy come from the `GameConfig` assigned to `GameManager`; resort value comes from the `GameManager` Inspector. If no config is assigned, coins and energy default to 1000 and 100 with a Console warning.
- The game state is saved to `resort_save.json` in `Application.persistentDataPath`.
- When the game starts again, the existing save is loaded automatically.
- The current implementation also **attempts to save when the application is paused or closed**.
- Press `S` during Play mode to save manually.

## Starting resort (BRYN-11 and BRYN-12)

- A new game has exactly three active buildings: Restaurant, BeachBar and Reception (BRYN-11). Each starts at level 1, consistent with BRYN-10.
- A new game has two available workers, stored as `workerCount` (BRYN-12).
- These defaults are created with each new `GameState`; separate games do not share building instances.
- Loading an older save that only contains coins, energy and resort value adds the starting buildings and workers while retaining those resource values. The next save includes the new fields.
- Saved building levels and active flags are retained. The base staff count is unlocked buildings minus one (minimum zero). Paid hires are added separately. Legacy saves start with zero paid hires.
- Workers are anonymous assignments to buildings. Named worker characters are outside prototype scope.

## Top bar HUD (BRYN-14)

- `Assets/Prefabs/UI/TopBarHud.prefab` shows coins, energy and resort value in three counters at the top left (background `top_bar_counter`, icon, TextMeshPro value). Stars are not part of it.
- `TopBarHud.cs` reads `GameManager.Instance.CurrentState` in `Update` and redraws a text only when its value differs from the last displayed one. There are no change events yet, so this is polling. While `GameManager.Instance` or its state does not exist yet, it waits without errors.
- Numbers use a space as thousands separator (`1250` -> `1 250`), see `TopBarHud.Format`.
- `SafeAreaFitter.cs` fits the prefab root to `Screen.safeArea`, so the counters keep their margin inside notches and rounded corners.
- Add the prefab as a child of `UIRoot` (Canvas). It does not block clicks (`raycastTarget` is off).
- To test it, add `GameManager` and `GameStateTester` to the scene and press `C` / `E` (see Debug controls).

### Wave forecast (BRYN-16)

- `WaveForecast` in `TopBarHud.prefab` sits under the counters (same `top_bar_counter` background, 300x80, TMP text, `raycastTarget` off). It shows `Vlna: N hostí`, where N = `WaveManager.Instance.GuestsPerWave`. Guest needs are drawn on arrival, so they are not part of the forecast. The label is short because `Ďalšia vlna: N hostí` did not fit the sprite legibly (it has no 9-slice border, so the background is not widened).
- It is visible while `WaveManager.IsWaveRunning` is false (before the first wave and after a wave) and hidden during a wave. It is also hidden when there is no `WaveManager` in the scene.
- `TopBarHud.UpdateForecast` polls in `Update` and touches the UI only when the visibility or `GuestsPerWave` changes (no per-frame allocations). The fields are `forecastRoot` and `forecastText`.
- `IsWaveRunning` turns false in `WaveManager.FinishWave`, so the forecast reappears when the result screen opens (behind its overlay), not after `Pokračovať`.
- Neither `StartWaveButton` nor `WaveManager` was changed.

## Start Wave button (BRYN-48)

- `Assets/Prefabs/UI/StartWaveButton.prefab` is a full-screen container with `SafeAreaFitter`; the button (`btn_start_wave`) sits bottom right. The sprite has no text, so the "Start Wave" label is a TMP child.
- `StartWaveButton.cs` (on the Button): a click sets `interactable = false` and calls `WaveEvents.RaiseStartWaveRequested()`. Nothing else runs in the handler (no SaveGame, Instantiate or Resources.Load), because BRYN-94 needs the wave animation to start within 100 ms of the click.
- `WaveEvents.cs`: static event `StartWaveRequested`. The wave logic (BRYN-49) subscribes to it.
- `StartWaveButton.SetInteractable(bool)` is for the wave logic to unlock the button again after the wave. Until BRYN-49 does that, the button stays locked after one click.
- In `SampleScene`, `UIRoot` contains `TopBarHud` and `StartWaveButton`; the EventSystem comes from the `UIRoot` prefab.

## Plavba a náhľad lodí (BRYN-20, BRYN-49, BRYN-94)

- V scéne `SampleScene` spusti Play Mode a klikni do okna Game. Medzi vlnami stlač **1**, **2** alebo **3**. Loď sa hneď ukáže pri móle. **T** prehrá celú skúšobnú plavbu, aj keď si ešte nevybral loď. **0** ukončí náhľad a vráti tlačidlo Start Wave.
- V náhľade malá loď privezie dvoch bežných hostí, zo strednej lode a jachty vystúpia všetci štyria VIP hostia. Náhľad nemení stav hry, rady ani štatistiky. Vo vlne bez prichádzajúceho VIP hosťa jazdí malá loď. Ak s vlnou prichádza VIP hosť, všetkých privezie stredná loď.
- `BoatController` čaká na `WaveEvents.StartWaveRequested`. Po vystúpení hostí ostáva pri móle až do ukončenia obsluhy a pred odchodom vezme späť nespokojných hostí.
- `BoatMotion` na prefabe `Boat` používa pivot obrázka ako výstup na palube. Vzdialenosť od `PierStart` sa nastavuje cez `Boarding Distance` v smere od `PierEnd`. Body `Stern` a `Bow` určujú polohu peny a tieňa voči pivotu po zrkadlení. Plavba aj kolísanie používajú herný čas.

## Wave: even guest arrival (BRYN-50, BRYN-92)

- `WaveManager.cs` (on the `WaveManager` object in `SampleScene`) defines the wave: `Guests Per Wave` (default 10) and `Arrival Spread` (default 60 s).
- Guests do not arrive at once: the boat sends them one by one with the same gap, `ArrivalInterval = Arrival Spread / (Guests Per Wave - 1)` (10 guests in 60 s = one every 6.7 s).
- `BoatController` takes the guest count and the gap from `WaveManager.Instance` during a wave. Without a `WaveManager` in the scene it behaves as before (2 guests).
- BRYN-92: the arrival of all guests (Start Wave click until the last guest reaches the island) must take at most 90 s. `WaveManager` measures it and logs `príchod trval XX s`; above 90 s it logs a warning. The remaining time up to 90 s covers the boat trip and the walk along the pier, so `Arrival Spread` is limited to 75 s.

## Wave end (BRYN-52)

- The wave ends after all guests have arrived and their queued or ongoing service has finished.
- `GuestManager` registers with `WaveManager.RegisterQueue` and waits until all its visits finish, including guests already inside buildings. This keeps the result screen from appearing before the final service completes. The queue counter itself counts only waiting guests.
- At the end `WaveManager` raises `WaveEvents.WaveFinished(WaveResult)` with guests arrived, coins earned during the wave and duration, and unlocks the Start Wave button.
- `WaveManager.IsWaveRunning` and `WaveManager.ArrivalFinished` can be read by other systems (e.g. the panel in BRYN-61).
- If the player starts the next wave while the boat is still taking departing guests away, the boat runs the new wave right after it returns instead of ignoring the click.

## Wave result screen (BRYN-54, BRYN-93)

- `ResultScreen.cs` is on `UIRoot`. It builds the result screen in code in `Awake` (dark overlay, panel, texts, `Pokračovať` button) and keeps it hidden. `Panel Sprite` and `Button Sprite` are optional; without them plain colors are used.
- On `WaveEvents.WaveFinished` it shows: guests, coins earned and duration of the wave.
- BRYN-93: the screen must appear within 100 ms after the wave ends. It is only switched on in the same frame (nothing is loaded or instantiated). At the end of that frame it logs `Výsledok vlny zobrazený za X ms`; above 100 ms it logs a warning.
- `Pokračovať` hides the screen and raises `WaveEvents.ResultScreenClosed`; `WaveManager` then unlocks the Start Wave button. Without a `ResultScreen` in the scene the button is unlocked right at the wave end.

## Guest assignment and queues (BRYN-64, BRYN-65, BRYN-67)

- `BuildingGuestQueue` owns a FIFO line and reserved places for one building. Food goes to Restaurant, Drink to BeachBar, and Room to Reception. Inactive buildings are excluded.
- At the end of the pier, `GuestManager` reserves a free place or adds the guest to the matching building's line. A reservation counts as occupied while the guest walks to the entrance, preventing overbooking. Only overflow guests count toward `GuestsInQueue` (BRYN-65).
- Guests visibly walk to the entrance or their queue position. At the entrance they disappear inside and service begins. Service progresses using game time; after completion, the served counter increments, the place is released, and the oldest waiter walks inside (BRYN-64). The remaining line moves forward.
- `IslandView` building slots configure `Service Seconds` (currently 10), `Guest Entrance Offset`, and `Guest Queue Step`. Positions use world units relative to the building anchor. `Assets/Prefabs/World/Island.prefab` contains the layouts for all three starting buildings.
- `BoatController` waits only for guests to finish the pier journey, so building queues do not hold the boat at the dock. Assignment happens before the arrival event, including for the final guest of a wave.
- Destroying a guest releases its reservation or removes it from the queue without counting it as served. Disabling `GuestManager` clears its own visits and reservations.

## Building info panel (BRYN-112, BRYN-139)

- `BuildingUpgradePanel` zobrazuje level, kapacitu pre hostí, obsadené pracovné miesta z celkového počtu (napr. 2/3) a aktuálny čas obsluhy jedného hosťa v sekundách. Čas zahŕňa aj aktívny boost.

## Hodnota rezortu pri kúpe a vylepšení (BRYN-121)

- Po potvrdení kúpy alebo vylepšenia sa k hodnote rezortu pripočíta suma z `Assets/Config/GameConfig.asset` zo sekcie **Resort value gains**. Kúpa pridá 500, vylepšenia na LV2 až LV5 postupne pridajú 750, 1 000, 1 500 a 2 000. LV4 a LV5 sú dostupné v testovacom režime.
- Test v Unity medzi vlnami začni klávesom **F8**, ktorý vypne ukladanie a odomkne budovy. Stlač **B**, aby sa bazén a bungalovy vrátili na staveniská. Cez **P** skontroluj počet dokončených vĺn a cez **N** ho podľa potreby zvýš aspoň na 3. Tieto kroky nemajú zmeniť hodnotu rezortu.
- Zruš kúpu bazéna a skontroluj, že mince aj hodnota zostali rovnaké. Potom kúpu potvrď. Pri počiatočnej hodnote 5 000 a bazéne na LV1 má horný panel po kúpe ukázať 5 500, po vylepšení na LV2 potom 6 250 a na LV3 potom 7 250.

## Odomknutie budov (BRYN-26, BRYN-27, BRYN-82)

- Bazén a bungalovy začínajú ako staveniská. Kúpa sa sprístupní po dosiahnutí potrebnej reputácie alebo počtu dokončených vĺn. Stačí splniť jednu podmienku.
- Bazén stojí 500 mincí a vyžaduje 100 XP alebo 3 dokončené vlny. Bungalovy stoja 1 000 mincí a vyžadujú 300 XP alebo 6 dokončených vĺn. XP sa pri kúpe neodpočítavajú.
- Hranice reputácie nastavíš v `Assets/Config/GameConfig.asset` cez `poolUnlockXp` a `bungalowsUnlockXp`. Počty vĺn a ceny sú v `BuildingState.Unlocks`.
- `WaveProgressTracker` sa vytvorí sám pri štarte hry (`RuntimeInitializeOnLoadMethod`, `DontDestroyOnLoad`), do scény ho netreba dávať. Pri `WaveEvents.WaveFinished` zvýši `wavesCompleted` a hru uloží až o jeden frame neskôr, aby zápis súboru nezdržal obrazovku s výsledkom (BRYN-93). `WaveManager` sa nemení.
- Ťuknutie na stavenisko otvorí `BuildingUnlockPanel`. Panel ukazuje postup v XP aj dokončených vlnách. Po splnení jednej podmienky sa zobrazí tlačidlo **Odomknúť** s cenou. Počas vlny alebo pri nedostatku mincí je tlačidlo neaktívne a panel vysvetlí dôvod.
- Odomknutie odpočíta mince, nastaví `isActive = true` a uloží hru. Budovu zobrazí `BuildingView` sám. Sprity panelu sa preberajú z `BuildingUpgradePanel.Instance` (4 verejné gettery), bez neho sa použijú farby.
- Odomknuté budovy zatiaľ nemajú potreby hostí (mimo tohto tasku).
- Testovanie: kláves `N` pridá dokončenú vlnu (pozri Debug controls).

## Settings (BRYN-18)

- Tlačidlo `Nastavenia` (`SettingsButton`) je v `TopBarHud.prefab` vpravo hore, mimo `Bars`. Ikona zatiaľ nie je, preto je tam sprite `btn_secondary` s TMP textom. Výmena za ikonu = zmeniť sprite v `Image` a vypnúť/zmeniť text `Label`.
- `Assets/Prefabs/UI/SettingsPanel.prefab` má vlastný Canvas (Overlay, `sortingOrder` 200, nad `BuildingUpgradePanel` so 100). `SettingsButton` ho vytvorí z prefabu (serialized `Panel Prefab`, bez `Resources.Load`) pri prvom otvorení, potom ho len zapína a vypína. Stmavené pozadie zachytáva kliky (nedá sa ťuknúť na budovy) a ťuknutím naň sa panel zavrie. Hra pod panelom beží ďalej.
- Panel má dva nezávislé prepínače: `Zvuky` a `Hudba` (zapnuté = `state_ok`, vypnuté = stlmený obrázok a text `Vyp`).
- `GameAudioSettings` (statická trieda) drží `SoundMuted` a `MusicMuted` a udalosť `Changed`. Ukladá sa cez `PlayerPrefs` (`settings.soundMuted`, `settings.musicMuted`) pri každej zmene, nie do `GameState` ani `resort_save.json`. Názov nie je `AudioSettings`, lebo ten patrí Unity.
- Hudba a zvuky sú v `Assets/Audio` (BRYN-17, BRYN-31, BRYN-53, pozri sekciu Hudba a zvuky).

### Ako napojiť vlastný zvuk
1. Pridaj `AudioSource` s tvojím zvukom alebo hudbou.
2. Pridaj na ten istý objekt komponent `AudioChannel` a vyber `Channel`: `Sound` (efekty) alebo `Music` (hudba).
3. Hotovo: `AudioChannel` nastaví `AudioSource.mute` pri zapnutí objektu aj pri zmene nastavenia za behu. Na tom istom `AudioSource` nenastavuj `mute` sám, prepísalo by sa.
4. Ak zvuk púšťaš cez `AudioSource.PlayClipAtPoint` alebo vytváraš `AudioSource` v kóde, pridaj `AudioChannel` aj tam (`gameObject.AddComponent<AudioChannel>().Kind = AudioChannel.Channel.Sound`), alebo si pozri `GameAudioSettings.SoundMuted` pred prehraním.

## Hodnotenie vlny (BRYN-80, BRYN-81, BRYN-83, BRYN-84)

- BRYN-81: spokojnosť hosťa sa počíta z čakania od príchodu na ostrov (koniec móla) po začiatok obsluhy v budove. Čas obsluhy sa nepočíta. Čakanie do `Satisfied Wait Seconds` (8 s) = 100 %, od `Unhappy Wait Seconds` (40 s) = 0 %, medzi tým rovnomerne. Chôdza k budove a státie v rade sa počítajú do čakania.
- `GuestManager` vyvolá statickú udalosť `GuestServiceStarted(hosť, budova, čakanie)` v momente, keď hosť vojde do budovy. `GuestState.arrivedAt` je čas príchodu na ostrov.
- BRYN-80: `WaveRating` (statická trieda, do scény sa nepridáva) zbiera spokojnosť hostí počas vlny. `WaveManager` ju vynuluje pri štarte vlny a tesne pred `WaveEvents.WaveFinished` doplní do `WaveResult`: `satisfaction` (priemer v %), `stars` (1 – 5) a `buildings`.
- Prahy hviezdičiek sú v `Assets/Config/GameConfig.asset`: `Min Satisfaction For 2/3/4/5 Stars` (20/40/60/80 %). 1 hviezdička je vždy minimum.
- BRYN-83/84: pre každú aktívnu budovu je v `WaveResult.buildings` počet hostí a priemerné čakanie. Budova je bottleneck, ak čakanie presiahlo `Bottleneck Wait Seconds` (15 s). Obrazovka s výsledkom ich vypíše v stĺpcoch „Čo vyšlo“ (nie bottleneck, aj budovy bez hostí) a „Čo treba vylepšiť“ (bottleneck).
- `ResultScreen` má nové voliteľné polia `Star Full Sprite` a `Star Empty Sprite` (`icon_star_full`, `icon_star_empty` z `Assets/Art/horny-panel`, Texture Type musí byť Sprite). Bez nich sa hviezdička nakreslí v kóde.
- Hostia, ktorí sa nedostali do žiadnej budovy (napr. chýba budova pre ich potrebu), sa do spokojnosti nepočítajú.

## Zmena personálu na budove (BRYN-37, BRYN-91)

- Keď sa budove zmení obsluha (`GameState.IsStaffed`), nad odznakom s pracovníkom sa objaví zelené `+1 personál` (pribudol) alebo červené `-1 personál` (ubudol). Text je na tmavej podložke, vystúpi nahor a za 1 s zmizne.
- `StaffChangeIndicator` si pridáva `BuildingView` sám (len ak má prefab priradený `Worker Badge Sprite`), prefab ani scéna sa nemenia. Pri prvom zobrazení budovy sa nič neukáže, len pri zmene.
- Nezáleží na tom, čo personál zmenilo (presun personálu BRYN-33/34, nový pracovník, kláves `W` v `GameStateTester`). Stačí, aby to bolo vidieť v `GameState.IsStaffed`.
- BRYN-40: nový člen personálu sa objaví v novej budove. Pri odomknutí budovy `GameState.ActivateBuilding` pridá pracovníka priamo do nej (ostatné priradenia sa nemenia). `BuildingView` zistí, že sa budova práve zmenila zo staveniska na hotovú a dostala pracovníka, a namiesto `+1 personál` ukáže `Nový personál!`.
- BRYN-91: zmena sa zobrazí do 100 ms. Text je vytvorený vopred a len sa zapne v tom istom frame, v ktorom `BuildingView` zmenu zistí (kontroluje ju každý frame, takže najneskôr o 1 frame). Na konci frame sa do Console vypíše `BRYN-91: ... zobrazený za X ms`, nad 100 ms varovanie.

## Hudba a zvuky (BRYN-17, BRYN-31, BRYN-53)

- Objekt `GameAudio` v `SampleScene` má komponenty `MusicPlayer` a `SoundEffects`. Skladby a zvuk sa priraďujú v Inspectore.
- BRYN-17: mimo vlny (pred prvou vlnou a medzi vlnami) hrá v slučke pokojná hudba `Assets/Audio/Music/music_relax.mp3`.
- BRYN-53: počas vlny (`WaveManager.IsWaveRunning`) hrá živšia hudba `Assets/Audio/Music/music_wave.mp3`. Pri štarte vlny sa skladby plynulo prelnú (`Crossfade Seconds`, 2 s), po skončení vlny späť. Obe skladby hrajú stále a menia sa len hlasitosti: pokojná po vlne pokračuje, živšia začne pri každej vlne od začiatku.
- BRYN-31: po úspešnom upgrade budovy `BuildingUpgradePanel` vyvolá statickú udalosť `BuildingUpgraded(budova)` a `SoundEffects` prehrá `Assets/Audio/Sfx/upgrade_sound.mp3`.
- Hudba aj zvuky rešpektujú prepínače v Nastaveniach (BRYN-18): `MusicPlayer` a `SoundEffects` si pre každý `AudioSource` pridajú `AudioChannel` (`Music` / `Sound`).
- Hudba má v nastaveniach importu `Load Type = Streaming`, aby sa celá skladba nenačítavala do pamäte.
- Autori (Pixabay, Pixabay Content License, uvedenie autora nie je povinné): `music_relax.mp3` – Music and Wallpaper: „Hawai Tropical Music Background“; `music_wave.mp3` – Vadim Makes Sound: „Atlas Kenya“; `upgrade_sound.mp3` – Pixabay.

## Zvýraznenie boostnutej budovy (BRYN-32)

- Kým je budova boostnutá (BRYN-72, do konca vlny), za ňou pulzuje zlatá žiara a budova sa v rovnakom rytme zafarbí do zlatista. Po skončení boostu sa vráti do pôvodného vzhľadu.
- Veľkosť žiary závisí od levelu budovy: level 1 = o 45 % väčšia ako obrázok budovy, level 2 = o 60 %, level 3 = o 75 %. Keďže sa počíta z obrázka, väčšia budova má aj väčšiu žiaru.
- `BoostHighlight` si pridáva `BuildingView` sám v `Awake`, prefab ani scéna sa nemenia. Žiara je mäkký kruh vytvorený v kóde, vycentrovaný na obrázok budovy. Vzhľad (rýchlosť pulzu, veľkosti podľa levelu, farby) sa dolaďuje konštantami na začiatku `BoostHighlight.cs`.

## Odporúčanie upgradu po vlne (BRYN-55)

- Po každej vlne `ResultScreen` pod stĺpcami „Čo vyšlo“ / „Čo treba vylepšiť“ zobrazí `Odporúčanie: ...` z `UpgradeAdvisor`.
- Návrh sa týka najdlhšieho bottlenecku (budova s najdlhším priemerným čakaním spomedzi bottleneckov z BRYN-83/84). Poradie: bez personálu → presunúť tam pracovníka (zadarmo); inak, ak nie je na max. leveli → vylepšiť na ďalší level s cenou (a koľko mincí chýba, počíta sa už s odmenou za vlnu); na max. leveli → použiť boost v ďalšej vlne.
- Bez bottlenecku: „Všade sa čakalo krátko – zatiaľ netreba nič vylepšovať.“ (slovo bottleneck sa hráčovi nezobrazuje).

## Verified existing behavior (BRYN-76, BRYN-77, BRYN-78, BRYN-79)

- BRYN-76 / BRYN-77: energy does not regenerate offline, and spent energy is not refunded.
- BRYN-78: five stars are achievable without boosts; a normal starting wave completed with five stars and no actions during the wave in Unity Play Mode.
- BRYN-79: wave ratings never fall below one star, including when the player takes no action; low satisfaction does not cause a loss.
- These stories were verified as already implemented. No gameplay changes or new test files were needed.

## Unhappy departures after a wave (BRYN-85)

- Unhappy guests are real guests of the wave: `WaveRating.GuestFinished` remembers everyone whose average satisfaction over all their needs is below `GameConfig.unhappyGuestBelow` (default 60%). `WaveResult.unhappyDepartures` is their count.
- The boat stays docked until everyone is served. Then the unhappy guests leave their last building with the warning icon, walk along the path (`IslandPath`) to the pier and board, and the boat sails away. Only then is the wave evaluated (`WaveManager` state `Departing`) and the result screen shows `Nespokojní: N`. With no unhappy guests the boat leaves right away. The departure is not counted into the wave duration.
- Departures are visual feedback only: they do not change served/queue counters, rewards or future waves.
- Unhappy guests of a running wave are saved with it (`WaveSnapshot`). Closing the game during the departure replays it after loading.
- Queues fold into rows of three (`BuildingView.GetQueuePosition`, slot fields in `IslandView`) so that they stay on land.

## Current limitations

- Regular upgrades currently stop at level 3. Use F8 or F9 in the Unity Editor for levels 4–5. Hiring is separate from transfers.
- Service duration is configurable per building and responds to staffing and boosts. Levels increase capacity, not service speed.
- Full wave/guest save-and-resume remains separate work. Persisting worker assignments does not resume an interrupted wave.
- Save-file corruption handling and validation still need to be implemented.

## Staff transfers and service (BRYN-33, BRYN-34, BRYN-35, BRYN-36, BRYN-39, BRYN-139, BRYN-142)

- `BuildingState.workerSlots` gives one worker slot at levels 1–3, two at level 4 and three at level 5. Guest capacity is independent.
- Tap an unlocked building and choose **Presunúť** between waves or **Presunúť personál** during a wave. Empty buildings receive workers and full ones send them. For a partially staffed building, choose **Presunúť sem** to receive or **Presunúť odtiaľto** to send. Pick another building to move one worker. Locked buildings are excluded and full destinations are disabled.
- Transfers are immediate and free, before or during a wave. `GameManager.TryTransferStaff` checks application pause and `Time.timeScale` before changing anything. The controls are disabled while paused; no new pause screen is introduced.
- `GameState.workerAssignments` stores one building ID per worker. Repeated IDs represent multiple workers at the same building. `WorkersAt` counts them and `IsStaffed` checks whether at least one is present. Assignments carry over between waves.
- New games assign two workers to Restaurant and BeachBar, leaving Reception empty. Unlocking Pool or Bungalows adds a free worker to that building and preserves previous assignments.
- Loading keeps assignments up to each building's slot limit and redistributes excess workers. The same check runs when the debug controls lower a building's level.
- The default speed is 0.33× with no workers and 1× with one. Each additional worker adds half the previous speed gain (`GameConfig.additionalWorkerGainRatio`). A 10-second service takes about 30.3, 10.0, 7.5 or 6.7 seconds with zero to three workers. Boosts halve these durations. Every occupied guest seat uses `BuildingView.ServiceSeconds` each frame, so transfers preserve progress.

## Worker hiring (BRYN-140, BRYN-141)

- Between waves, open an unlocked building with a free worker slot. **Najať** shows the price before confirmation. Confirming spends coins and assigns one worker there. During waves the same space shows the boost action.
- The first hire costs 400 coins. Each paid hire raises the next price by 200 across the resort. Transfers and building unlocks leave the price unchanged. Saves store `hiredWorkerCount` and assignments.
- Hiring stops at 80% of all unlocked worker slots, rounded down, counting free staff too. Tune `firstWorkerCost`, `workerCostIncrease` and `workerCapRatio` in `GameConfig`. At least one slot stays free.
- Regular upgrades currently end at level 3, where free staff already reach the limit. In Play Mode press **F9** for 15 slots and a hiring limit of 12. Confirm a hire and check that the next offer rises to 600. Press **P** to inspect the roster. F9 disables saving for that session.

## VIP invitations (BRYN-82, BRYN-143)

- Open **VIP pozvánka** below **Stav rezortu** before or during a wave. The wave keeps running while the preview is open. The result screen takes priority when the wave ends.
- **Prijať** reserves a place on the next wave boat. Accept before starting a wave to bring the VIP with that wave. Accept during a wave to bring the VIP with the following one. **VIP • ďalšia vlna** opens the board while waiting, **VIP prichádza** during arrival and **VIP návšteva** once ashore.
- **Neskôr** keeps the offer available across waves. **Odmietnuť** hides it until the wave ends. Declined and unanswered offers rotate to the next guest on wave completion. No choice changes resources, ratings or regular guest counts.
- The Travel Blogger is always available. The Wedding Couple joins the rotation at 200 XP, the Investor at 500 XP and the Influencer at 750 XP. Change the thresholds in `GameConfig`. The rotation uses XP earned in the wave that just ended and skips locked guests. Accepting a VIP costs no XP.
- Loading a save preserves accepted visits and their requests even below the threshold. A locked pending or deferred offer is replaced by the Travel Blogger. `Assets/Scripts/Core/VipOffer.cs` defines each guest's destinations, staff and material costs for both the preview and board.
- In Play Mode press **F8** to disable saving, then **X** to add 50 XP per press. Use **V** to cycle unlocked guests and **P** to inspect the current offer and XP.

## VIP request board (BRYN-147)

- The medium boat brings the VIP and the usual number of regular guests together. Follow the dark teal **VIP** badge with a gold rim as the visitor steps off first during the docking pause. Later waves use the small boat while the VIP remains on the island. The VIP never enters regular queues, occupies a service seat or contributes to wave statistics and ratings.
- Each visit has three basic requests and one optional bonus. **Čaká na materiály** means the player must tap **Dodať** and confirm the full amount. Delivery deducts materials once and makes that request **Pripravená**. Zero-cost requests start ready.
- Once ashore, the VIP automatically starts the first ready request in list order, skipping any still waiting for materials. **VIP je na ceste** indicates travel. **Prebieha** counts down only at the destination, for 10 seconds by default (`GameConfig.vipRequestSeconds`). **Dokončená** indicates completion.
- The VIP walks to the same entrance as regular guests, disappears with the badge during service and reappears at the door afterwards. This also applies when resuming service from a save. SPA uses the preview building. At locked sites and on the pier the visitor stays visible and service still proceeds.
- The save includes the material balance, request states, service time remaining and the guest's position on land. `WaveSnapshot.carriesVip` preserves the passenger list when an interrupted wave resumes. Visitors already ashore resume in place. The visitor strolls while waiting and stays after completion. Departure, ratings and rewards belong to BRYN-156.
- Materials start at zero. Wave rewards are pending BRYN-126. In Play Mode press **F8** or **F9** to disable saving, then **M** to add 10 materials. Accept a guest, start a wave, watch the arrival, reopen the board and supply a request. Use **V** to cycle guests for testing. **K** pauses and resumes service.

## VIP staff requirements (BRYN-150)

- **VIP pozvánka** and **VIP požiadavky** show the required role and maximum stars for each request, including the bonus. A missing manager or specialist limits that request to **3/5**. A hired role or no staff requirement allows **5/5**. Roles apply automatically across visits and never replace materials.
- Each request saves its cap when it starts, just before the walk. Hiring between waves can improve any request still waiting to start. For older saves, requests already in progress or completed use the saved roster once. BRYN-156 will use these caps for the final visit rating.
- To check this in Play Mode, press **F8**, open the Travel Blogger invitation and choose **Neskôr**. Hire the Captain via **Manažér a VIP** in an unlocked building. Reopen the invitation and check that the cruise now shows **5/5**. Accept and start a wave. Check-in can finish even without the Receptionist.

## Managers and VIP specialists (BRYN-38)

- Between waves, open any unlocked building and tap **Manažér a VIP**. Each role is a one-time purchase. Managers and specialists use no worker slots and leave worker prices unchanged. Older saves start with an empty `GameState.hiredRoles` list.
- Each building has its own manager. Reception has the Receptionist, Restaurant the Chef, Beach Bar the Bartender, Pool the Lifeguard and Bungalows the Bellhop. Each costs 800 coins and multiplies service speed by 1.2 for all seats in that building, including when unstaffed or boosted.
- Butler and Captain cost 1,000 coins each and belong to the whole resort. They have no wave effect. VIP requests check ownership with `GameState.HasRole`.
- Tune `managerCost`, `specialistCost` and `managerSpeedMultiplier` in `GameConfig`. In Play Mode use **F9** to test without saving, hire a manager, then tap **Späť** to compare service time. Press **P** to inspect the roster.
- `StaffAllocationPanel` builds uGUI/TMP controls using the sprites already assigned to `BuildingUpgradePanel`. No prefab, scene, input-system or package changes are needed.

## Sudden rush (BRYN-56, BRYN-57)

- `SuddenRush` creates itself at startup (like `WaveProgressTracker`); no scene or prefab changes. Parameters are constants at the top of `SuddenRush.cs`: wave 2 (`wavesCompleted + 1`), 45 s after wave start, 6 guests, spread over 10 s (first guest immediately, then every 2 s).
- Time is wave time (`WaveManager.ElapsedSeconds`, based on `Time.time`), so the BRYN-51 pause stops both the trigger and the spawning. The rush does not pause the wave or the boat.
- The target is chosen at trigger time: an active, unstaffed (`GameState.IsStaffed == false`) building with a guest need and a building view. With several candidates one is picked at random. Without a candidate the rush is skipped with a `Debug.Log`.
- Rush guests do not come by boat: `BoatController.SpawnPierGuest` spawns them at `PierStart` and they walk to `PierEnd` like boat guests, each with the single need of the target building. They are registered through `GuestManager.RegisterGuest(guest, needs)`, which never calls `WaveManager.TryTakePlannedNeeds`, so the wave plan and the `WaveRequestPanel` forecast do not change (the forecast does not announce the rush).
- `WaveManager.AddExtraGuests` adds all 6 guests to `waveGuests` before the first one appears, so the wave cannot finish early and the rush guests count in the result and the reward. Rush guests that are never created or are destroyed on the pier are removed from the wave (`CancelExtraGuests`), so the wave cannot get stuck.
- Events for future UI (BRYN-58/59/60): `SuddenRushEvents.SuddenRushStarted(BuildingType target)` and `SuddenRushEvents.SuddenRushEnded` (raised after the last rush guest has spawned). For now only `Debug.Log("Sudden rush at <building>!")`.
- Save/resume (BRYN-51): `WaveSnapshot` stores `extraGuests`, `extraArrived`, `rushDone` and `rushTarget`. Rush guests on the island are saved like other guests. After loading, the boat brings only the missing planned guests and `SuddenRush` re-spawns the rush guests that had not reached the island yet. A rush saved before it started still happens at 45 s; a rush that already started is not repeated. Old saves load as "no rush yet".
- Debug: `R` (in `GameStateTester`) triggers a rush immediately in any running wave, unless the previous rush still has guests that have not reached the island.

## Sudden rush UI (BRYN-58, BRYN-59, BRYN-60)

- `SuddenRushUi` creates itself at startup (like `WaveProgressTracker`) and builds its own uGUI/TMP canvas in code; no scene or prefab changes. All tuning constants (phase length, sorting order, sizes, colors, glow pulse) are at the top of `SuddenRushUi.cs`.
- On `SuddenRushEvents.SuddenRushStarted` a rush phase of `PhaseSeconds` (20 s) of game time (`Time.time`) starts, so the BRYN-51 pause freezes it. The phase ends after 20 s or on `WaveFinished`. `SuddenRushEnded` (last rush guest spawned) does not change the UI.
- Canvas: Screen Space Overlay, 1920x1080, match 0.5, inside a `SafeAreaFitter` container, `sortingOrder = 85` (above the HUD, below `WaveRequestPanel` 90, building panels 100/150, Settings 200 and `PurchaseConfirmationPanel` 1000).
- BRYN-58 banner: top center, 120 units below the safe-area top (under the top bar and Settings, between the wave forecast and the guest counters), 700x80, red with white text "Náhly nával: <building>!" (`WaveRating.DisplayName`). It does not block taps (`raycastTarget = false`, `CanvasGroup.blocksRaycasts = false`). Short zoom-in and a gentle pulse; it is shown only for `BannerSeconds` (4 s of game time) and fades and shrinks during the last 0.5 s, so it does not cover the target building for the whole phase. Every `SuddenRushStarted` (resume, debug `R`) shows it again for 4 s.
- BRYN-59 glow: `SuddenRushHighlight` is added to the target building's GameObject in code (`GuestManager.Instance.GetBuildingView`) and destroyed at the end of the phase; `BuildingView` is unchanged. It uses the soft circle from `BoostHighlight.GetGlowSprite()` (now `internal`) in red, larger, faster and one sorting layer behind the golden boost glow, so both are visible together. It tints the building only while no boost is active (otherwise `BoostHighlight` owns the building color).
- BRYN-60 prompt: bottom center, built lazily on the first rush (so `BuildingUpgradePanel.Instance` sprites are available). Buttons use `ButtonSprite` / `SecondaryButtonSprite`; the panel uses `PanelSprite` only if it has 9-slice borders (`popup_panel.png` currently has none and would be distorted at 740x210), otherwise a cream fallback color. Layout: non-modal (no blocker, the wave keeps running), 740x210, scaled down (min 0.65) when the screen is too narrow to keep clear of the Building status panel (left) and Start Wave (right). Buttons:
  - **Presunúť personál sem** opens `StaffAllocationPanel.Show(target)`; disabled during pause.
  - **Použiť energiu (-N)** goes through `PurchaseConfirmationPanel` and `BuildingView.TryActivateBoost`, re-validated after confirmation like the boost in `BuildingUpgradePanel`. Disabled with a reason when energy is short, the boost is already active or the building has no view. With 0 energy the event still works (AC8): the other options remain.
  - **Ignorovať** only hides the prompt; the rush arrives normally.
  - The prompt hides on a choice (confirmed boost, Ignore), when the target becomes staffed, at the end of the phase or on `WaveFinished`.
- Save/resume: the UI stores nothing. After loading, `SuddenRush.RestoreFrom` raises `SuddenRushStarted` again (only if rush guests are still missing); the phase restarts from 20 s and the single banner/glow is reused (no duplicates). The debug key `R` behaves the same.
