# How to edit the Haldane yard intro

The whole intro is one Timeline: `StoryIntro_Cut.playable` in this folder. Everything is on it: cameras, the shutter, the car, the revs, the headlights, the fade, the titles and the sound. Change the Timeline and the film changes.

## 1. Open it

1. Open the scene `Assets/_ShiftRush/Scenes/StoryIntroDemo.unity`.
2. Menu **Window > Sequencing > Timeline**. Dock the window under the Scene view.
3. In the Hierarchy, click **Story Intro Director**. The Timeline window fills with tracks.
4. Drag the white playhead along the top ruler to scrub. The Game view shows the shot, the door lifts and the car moves.
5. Press **Play** in Unity to watch it with sound. Press **R** in Play mode to restart it.

Scrubbing shows the cameras, door, car, fade and titles. Sound, flames, smoke and wheel spin only run in Play mode.

## 2. What each track does

| Track | What it controls |
|---|---|
| Cameras | Which shot is live. Each block is one camera shot. |
| Picture car (drive, throttle, headlights) | Where the car is, how hard the engine revs, and the headlight flicker on. |
| Shutter (opening) | When the garage door lifts and how fast. |
| Screen (fade, caption, title) | The fade from black at the start, the "COUNTY LINE DOCKS" caption and the GRIP PRO title. |
| Ambience - wind | The wind bed under everything. |
| Engine - starter | The engine starting in the dark. Muffled because the door is shut. |
| Car SFX | Turbo blow-off, gear shift and brakes. |
| Music | Kicks in on the launch. |

## 3. Cutting: change when shots start and end

- **Move a shot:** drag its block left or right on the Cameras track.
- **Make a shot longer or shorter:** drag the left or right edge of the block.
- **Hard cut:** blocks touch end to start. This is the default, and it is how films cut.
- **Smooth blend between two shots:** drag one block so it overlaps the next. The overlap becomes a camera blend. Short overlaps (0.3 to 0.8 s) feel like a whip. Long ones (1.5 s and up) feel dreamy.
- **Remove a shot:** right click the block and choose Delete.

The camera move inside a shot always stretches to fit its block. A longer block makes a slower, calmer move. A shorter block makes a faster, punchier one.

## 4. Moving the camera inside a shot

Every shot lives under **Cinematic cut > Shots** in the Hierarchy. Each one has three children:

- **From**: where the camera starts.
- **To**: where the camera ends.
- **Camera**: the Cinemachine camera. Leave it alone, because the script moves it.

To change a move:

1. Click the shot (for example `02 Inside - tyre in the dark`). An orange line in the Scene view shows the path.
2. Select **From** or **To** and move or rotate it with the normal Scene tools.
3. Tip: in the Scene view, line up the view you want, select From or To, then press **Ctrl+Shift+F** (Cmd+Shift+F on Mac) to snap it to your view.

On the shot itself (the `StoryIntroShot` component) you can also change:

- **Move curve**: the speed of the move. A flat start and end eases in and out. A straight line is robotic.
- **Field Of View**: start and end zoom. Lower numbers zoom in. A slow zoom in (for example 40 to 33) builds tension.
- **Dutch**: start and end camera roll in degrees. A little roll (3 to 6) makes action feel wild.
- **Framing**: Full, Horizontal (letterbox bars) or Diagonal (the red slanted bars).
- **Show Helicopter** and **Foreground** (parts allowed to break out over the bars, like the tyre).

Shots with a **Look At** target on the Camera (shots 3 to 6) always turn to follow it, so they pan by themselves. To change what they follow, drag a different object into Camera > Look At. The focus marks are `Focus - body`, `Focus - rear` and `Focus - nose` on the car, and `Focus - yard reveal` in Cinematic cut. To make the pan snappier or lazier, change **Aim > Horizontal Damping** on the Camera. Lower is snappier.

Camera shake comes from **Noise > Amplitude Gain** on each Camera. 0 is a tripod and 1 is handheld.

## 5. The car, the revs and the door (keyframes)

1. On the Timeline, double click the **Picture car - drive and revs** block. The Animation window opens.
2. On the left you see the animated values:
   - **Position Z**: how far forward the car is. Flat keys mean it is parked. A steep slope means it is fast.
   - **Throttle**: 0 is idle and 1 is full rev. Each spike is a rev.
   - **Ignition**: 0 is engine off and 1 is running. It switches on just after the starter sound.
   - **Headlight intensity**: the flicker when the lights come on.
3. Switch the Animation window to **Curves** (bottom left) to see and drag the curves.

To add a rev: put two keys on Throttle close together, one going up to about 1 and one dropping back to about 0.1. **Dropping quickly from a high rev makes the exhaust crackle by itself**, with pop sounds, flames out of the pipes and an orange flash on the floor. You never place the flames by hand. Shape the throttle and they follow.

To change when the door opens, double click **Shutter - lift** and move its keys. The door light, dust fall, motor sound and clunks all follow the door. The engine stays muffled until the door is open, and the camera is outside.

## 6. Sound

- **Move a sound:** drag its block on the audio tracks.
- **Fade a sound in or out:** drag the small triangle at the top corner of the block. That is the ease in or out.
- **Louder or quieter:** select the block and change **Volume** in the Inspector.
- **Swap a sound:** drag any audio file from the Project window onto a track at the time you want.
- **Music:** select the music block. **Clip In** in the Inspector skips the start of the song. Slide it until the drop of the song lands exactly on the launch (16.5 s). This is the single biggest "movie" upgrade you can make by ear.

Always-on sounds live under **Cinematic cut > Sound**:

- **Helicopter rotor**: pulsed into thumps by the script. Change Rotor Volume and Rotor Beats Per Second on Story Intro Director.
- **Generator hum** and **Shutter motor**.

The engine loops are on the car under **Cinematic engine audio**.

## 7. Fade, caption and title

Double click the **Screen - fade and titles** block. You get three curves:

- **Fade to black alpha**: 1 is black and 0 is clear.
- **Location caption alpha**.
- **Title card alpha**.

To change the words, edit the text objects under **Story Intro Director > Cinematic Matte > Location caption** and **Title card**.

## 8. The shot list as built (37 s)

| Time | Shot | Beat |
|---|---|---|
| 0.0 to 3.6 | Black | Wind rises. The engine coughs awake behind a shut door. Slim keys in on the radio. |
| 3.6 to 10.0 | 01 Haldane door - slow push in | Fade up on the sign and drift down to the shutter. Two muffled revs behind the steel. Caption. |
| 10.0 to 14.5 | 02 Inside - tyre in the dark | Shutter lifts, light crawls across the wheel, headlights flicker on, big rev and crackle. Slim talks about the race. |
| 14.5 to 18.5 | 03 Rear - exhaust against the light | Rev, lift-off, flames out of the quad pipes at the lens, turbo blow-off. Slim talks about the rival. |
| 18.5 to 22.5 | 04 Threshold - the nose creeps out | Engine burbles, the car rolls toward the open door. Slim's last word. |
| 22.5 to 25.8 | 05 Launch - whip past | Full throttle, tyre smoke, the music drops, gear shift crackle, whip pan. |
| 25.8 to 37.0 | 06 Yard - helicopter reveal | Crane halfway up, hold on the yard and the city behind it, GRIP PRO title, fade out. |

**Pacing.** The builder writes every time on the old 27 s grid and stretches each shot through the `Pace` table at the top of `StoryIntroCutBuilder.cs`. To make a whole section slower or faster on the next rebuild, change its number there. For one-off changes just drag blocks on the Timeline.

## 9. Slim's radio talk

The talk lives in `IntroTalk_Haldane.asset` in this folder. Rebuilding the cut never touches it.

- Each **beat** keys in at a time on the Timeline (**At**) and stays up for **Hold** seconds after it types out.
- Each beat has a **pool** of lines. One is picked at random every time the intro plays, so it never sounds the same twice.
- `{TRACK}`, `{RIVAL}` and `{CAR}` are filled in from **Story Intro Radio** on Story Intro Director. Change them per race.
- Drop a recorded line into **Voice** and it plays through the radio filter (the Radio voice object under Cinematic cut).
- To make a second set of talk (for another race or the game intro), right click in the Project window and pick **Create > SHIFT RUSH > Intro Talk**, then drag it into Story Intro Radio > Talk.

## 10. The city backdrop

Menu **SHIFT RUSH > Story Intro > Build City Backdrop** rings the yard with MegaCity buildings in layers: docks close, offices behind, a skyline far off, and towers behind the warehouse. No colliders and the far rows cast no shadows. Move, swap or delete any building under **City backdrop** in the Hierarchy. Running the menu again replaces only that object.

## 11. Starting fresh

Menu **SHIFT RUSH > Story Intro > Build Cinematic Cut** rebuilds everything from scratch. **This throws away your edits** (it asks first), so only use it if you want to start over.

To go back to the old fixed-camera version, clear the **Timeline** field on Story Intro Director and switch the **Editable shot cameras** object back on.

## Director's rules of thumb

- Every cut needs a reason: a new piece of information, a sound hit, or a change in energy.
- Let the sound lead. Cut a few frames *after* a rev or a clunk starts, not before.
- Hold the calm shots longer and make the action shots short. The contrast is what makes the launch hit.
- Change the camera height between cuts (high, low, low, eye level, high). Two shots in a row at the same height feel flat.
- Keep a little camera movement in every shot. A dead still camera reads as a security camera.

## 12. Where it plays in the game

- **First launch:** the comic intro plays, then the yard film loads on its own (`StoryIntroFlow` on Story Intro Director). When it ends, or the player presses any key, story episode 1 starts straight away on County Line with Dusk weather, so the film flows into the first race. If that episode can't start, the game falls back to the main menu. Opening the scene yourself in the editor does none of this, so editing is unaffected.
- **Every story race:** after the pre-race call, Slim talks on the radio from Go Live through the loading screen into the race start. One random line per beat from `Resources/SR_LiftOffTalk.asset`. Beat times there are seconds from Go Live. Skipping the ride hushes him.
- To see the first-launch flow again, use SHIFT RUSH > Save > Reset Progress (keep settings) and press Play in MainMenu.

## 13. The player's car in the film

In Play mode the film shows the car the player drives (the Zephyr on a fresh save), with their fitted parts. `StoryIntroPlayerCar` on the picture car hides the Nemean body, stands the player's car on its tyres in the same spot, and moves the exhaust flames, smoke, headlights and focus marks to its nose and tail. In the editor you still see the Nemean, so framing a shot is unchanged. Untick **Use Player Car** to always film the Nemean.

## 14. Weather (any race)

- Open **SHIFT RUSH > Tracks > Weather Wizard**. It lists every weather the game offers (Dusk, Golden Hour, Rain, Storm, Night).
- Each one is a data asset in `Assets/_ShiftRush/Weather`. It holds the sky, sun, fog, colour look, the rain or snow prefab with an **Amount**, the drops-on-the-lens effect and the rain sound.
- **Make a new one:** drag a Kroma profile into "From Kroma profile" and press Make, or light a scene how you like and press "Make from the open scene's lighting". **Preview** shows it on the open scene, and **Put scene back** undoes the preview.
- **Story:** each episode has a `weather` id in SR_Story (episode 1 = `dusk`, which matches this film).
- **Quick Race:** players pick it on the track page with the WEATHER button. "Track default" keeps the track's own lighting.
- **A track's own default:** in SR_RaceCatalog each track has **Default Weather**. Meridian Six and Harbour to Heights use `day`. Empty keeps the scene's own lighting. Order of who wins: story episode, then the Quick Race pick, then the track default.
- **Day** is real daylight (blue sky, white sun, neutral colours). Rebuild it with SHIFT RUSH > Tracks > Weather: Build Day Preset.
