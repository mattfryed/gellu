# Gellu game design document

**Version 0.1, December 19, 2026**

Guide a liquid figure through a course of neon and porcelain. The goop that reaches the last wall sets the score and leaves a unique splat.

This is the working design reference for the Unity prototype. Values reflect the [saved scene](../Assets/Scenes/Gellu.unity) and project files on the date above, including work since the last commit. Update this document alongside changes to the game. For setup and test instructions, see the [README](../README.md).

## Contents

1. [The game at a glance](#chapter-01)
2. [Title, calibration and retry](#chapter-02)
3. [Controller and movement](#chapter-03)
4. [Course rhythm and difficulty](#chapter-04)
5. [Gates, contact and feedback](#chapter-05)
6. [Score, damage, recovery and Best Splats](#chapter-06)
7. [Body, pose and inertia](#chapter-07)
8. [Living liquid, cuts and regrowth](#chapter-08)
9. [Pickups and growing layers](#chapter-09)
10. [Camera, tunnel and materials](#chapter-10)
11. [The final splat](#chapter-11)
12. [Ceramic relief and finish light](#chapter-12)
13. [Preview, tuning and presets](#chapter-13)
14. [Runtime and rendering](#chapter-14)
15. [Validation and open decisions](#chapter-15)

<a id="chapter-01"></a>

## 01. The game at a glance

Gellu is a single-player arcade game about getting as much of a liquid body as possible to the end of a fall. Tilt to line up, change shape to fit, and leave a splat of whatever survives.

### What the player decides

Read the next opening while falling. Choose a pose, turn it to the required angle, then slide into place. Turning costs time because it stops translation. A last-second correction can swing a wrist into the glass even when the torso is centered.

A clean pass through neon rewards precision. Steering around a tube may save a limb at the cost of the center pickup. Porcelain demands a tighter answer because every part left outside the hole is lost.

### Why keep collecting?

Goop is the score, the repair supply and the material for the final image. Surplus makes Gellu thicker, which can make the next pass harder. The last wall records the surviving pose and the colors earned on the way down.

### Current scope

The Windows prototype has an untimed Fit Test and a timed course. A full run takes 88.65 seconds across 40 events, plus calibration and the result. A controller, mouse or keyboard can play the entire course locally.

**Project files**

[GelluGame.cs](../Assets/Gellu/GelluGame.cs), [Course.cs](../Assets/Gellu/Course.cs), [Goop.cs](../Assets/Gellu/Goop.cs), [Assets/Scenes/Gellu.unity](../Assets/Scenes/Gellu.unity)

<a id="chapter-02"></a>

## 02. Title, calibration and retry

Five versions of Gellu form the title. Pressing start turns the word into the player while the controller learns its resting position.

### The five poses

The orange G curls upside down. Yellow E reaches in three directions. The mint L sits, the blue L lifts its legs and the pink U curls into a cradle. Staggered slips and recoveries keep the word legible. Each body uses the player’s proportions, joints and fluid shading with its own currents and shedding rhythm.

| State | What happens |
| --- | --- |
| Ready | After 0.25 s either button can interrupt the landing. Practice is enabled in the saved scene. Blue chooses Fit Test and red starts the course. With Practice off, either starts the course. |
| Calibrating | Release the buttons and hold still for 1.03 s. The pointer locks and hides. The first 0.25 s allows settling before neutral sampling. Course time stays at zero. |
| Play | Fit Test holds one target indefinitely. The course advances automatically, checking one gate at a time. |
| Final Splat | The last pose freezes on contact. Qualifying players enter initials and see their place in the Splat Gallery. |
| Out of Goop | Running out ends the course immediately. The run stays off the boards. |
| Retry | Once the results offer a retry, either button starts a fresh course through calibration. After 15 s of inactivity the game returns to the title by default. |

### Attract mode

By default the idle cabinet shows the animated title for 12 s, the winning splat for 6 s and the Splat Gallery for 10 s. With a populated event board, the first cycle features the event winner and standings. Later cycles alternate with All Time. Empty boards are skipped. A button press interrupts the cycle and uses the same start choices as the title.

### Focus recovery

Losing focus releases the pointer. During play, press either button on return and hold still. Gellu keeps the pose, angle, position, goop and current gate. That gate’s timer restarts.

**Project files**

[TitlePoses.cs](../Assets/Gellu/TitlePoses.cs), [TitleSequence.cs](../Assets/Gellu/TitleSequence.cs), [TitleScreen.cs](../Assets/Gellu/TitleScreen.cs), [Resources/GelluTitle.shader](../Assets/Gellu/Resources/GelluTitle.shader), [GelluGame.cs](../Assets/Gellu/GelluGame.cs)

<a id="chapter-03"></a>

## 03. Controller and movement

The Get Tilted controller behaves like a relative mouse. Tilt commands a travel speed. Returning the box to neutral stops Gellu at the current position.

| Action | TiltBox | Mouse | Keyboard |
| --- | --- | --- | --- |
| Fit Test from title | Blue triangle | Left click | Space |
| Course from title | Red hexagon | Right click | Enter |
| Move | Tilt | Move | Arrows |
| Cycle pose | Tap either button | Click either button | Space |
| Turn in place | Hold either button and tilt sideways | Hold either button and move sideways | Left Shift and left or right |
| Switch mode and reset | Hold both over 0.85 s | Hold both over 0.85 s | Enter or hold Left Shift and Space |
| Choose an initial | Tilt sideways | Move sideways | Left or right arrow |
| Confirm an initial | Tap either button | Click either button | Space or Enter |
| Back up one initial | Hold either button | Hold either button | Backspace |
| Retry after result | Either button | Either button | Space or Enter |

### What to expect

Lay the board flat with USB facing away. The scene assumes blue is left click and red is right click. Swap Buttons affects only the title choices. Reverse Vertical is on and Reverse Horizontal is off in the saved scene. With Keyboard Preview on, arrows substitute 61% of maximum rate per axis. Left Shift and horizontal arrows turn at a controlled speed. P compares lenses during play.

Press either button to stop travel immediately. Release before Hold Seconds (0.18 s) to cycle the pose once and resume travel. Keep holding to turn in place. Raise one handle and lower the other to set the angle. A steady tilt holds the angle and a level box brings Gellu upright.

Release while tilted to lock the displayed angle without changing pose, then level the box. Release Delay pauses travel for 0.13 s after a turn. If the box is still leaning sideways, the game waits up to another 0.25 s for it to level out. Pressing both buttons cancels the single-button gesture until both are released. Holding both for more than 0.85 s still switches modes and resets the run.

### Input processing

TiltInput samples at least 0.65 s of motion for neutral. For travel it subtracts that rate, smooths over 0.065 s and maps a 65–1,600 range through a 1.15 exponent. Full travel is 11.09 units/s in the saved scene. The center is limited to ±5.36 horizontally and ±2.22 vertically.

The stock firmware sends mouse movement and clicks. TiltInput estimates roll relative to neutral from the horizontal mouse rate. At the default Rotation Gain of 2, a 37.5° tilt targets 75°. Degrees Per Second limits how fast Gellu approaches the target to 320°/s. Snap Degrees defaults to 3° around each 15° increment. A slightly wider release threshold prevents small hand movements from breaking the snap.

A neutral reading above 78% on either axis triggers a warning. Its suggestion to hold both also switches modes and resets progress. Use focus recovery to preserve an active run.

**Project files**

[TiltInput.cs](../Assets/Gellu/TiltInput.cs), [GelluGame.cs](../Assets/Gellu/GelluGame.cs)

<a id="chapter-04"></a>

## 04. Course rhythm and difficulty

The first eight events teach one action at a time. Three rounds then ask the player to hold a shape while an opening moves inward, switch sides and recover goop.

| Section | Events | Time (s) | What changes |
| --- | ---: | ---: | --- |
| Introduction | 8 | 25.30 | Four outlines, two solids and two pickups. |
| Round 1 | 9 | 19.45 | 0.260 clearance. Two Echo gates per side. Level or 15° turn. |
| Round 2 | 11 | 20.85 | 0.215 clearance. Three Echo gates per side. Level or 45° turn. |
| Round 3 | 11 | 20.25 | 0.170 clearance. Three Echo gates per side. Level or 75° turn. |
| Finish | 1 | 2.80 | Free pose and position for impact. |
| Total | 40 | 88.65 | Nominal time from first approach to splat. |

### Fixed introduction

Start in Spread at center, then follow a second Spread outline right and up. Switch to Straight for a solid wall there. Squat at center, collect two blobs to the left, then turn Squat 30°. Return to Spread at center for the last solid wall.

### How a round is dealt

Each round has two groups on opposite sides. The first pose is random and the next group advances one pose. Within a group, hold the same pose and angle. The opening steps inward on each Echo and ends at a solid wall. A turn, when present, follows the side.

The first Echo takes 4.0, 3.7 or 3.4 s by round. The next takes 1.25 s. Rounds 2 and 3 add a 1 s Echo. The wall takes 2 s. After both groups, three pickups allow 1.65 s each.

### Reproducing a route

Seed 0 chooses a new run seed. A fixed nonzero value repeats the route. When the event board is active, a nonzero Fixed Event Seed takes precedence. Six distinct bends are dealt without replacement. Bend Strength 0 straightens the view while retaining the targets. Timing uses unscaled frame time capped at 0.075 s per update.

**Project files**

[Course.cs](../Assets/Gellu/Course.cs), [GelluGame.cs](../Assets/Gellu/GelluGame.cs), [FlightPath.cs](../Assets/Gellu/FlightPath.cs)

<a id="chapter-05"></a>

## 05. Gates, contact and feedback

Each gate resolves once when it reaches Gellu. A dashed guide marks the opening at the impact plane for Outline, Echo and Solid gates. The guide grows from zero thickness over 0.22 s and tapers back to zero in the last 0.17 s. Short intervals compress those times. Fit Test keeps the stroke open.

| Gate | Contact rule | Reward |
| --- | --- | --- |
| Outline | Only the single neon tube cuts. Passing entirely outside it can spare the body. | +6 on a clean center pass. |
| Echo | The original tube and three outward copies cut. Material between tubes survives. | Same +6 condition, once per gate. |
| Solid | Every surviving sample outside the opening is cut. The visible bevel adds no hazard. | No bonus. |
| Pickup | Any surviving material within 0.19 units of the center counts. A glancing miss costs nothing. | +17 once. |
| Finish | Capture the current body at any angle and position. | Keep the score. |

### Why 100% fit can still cost goop

Fit counts surviving samples inside the opening, including its clearance. A sample just inside the edge still overlaps the neon. For example, 0.03 units inside is within the tube’s 0.052 half-width. A bonus needs center contact, zero cuts and an unrounded fit above 99.9%.

The guide brightens in the same hue when every surviving sample is inside and clear of the cutting band. This can differ from the rounded HUD percentage. The brightness cue is independent of the center pickup.

The HUD samples fit about every 65 ms and rounds to a whole percent. Crossing checks the current pose again. The bar measures time through this event. The counter shows course progress, and gains or losses appear for 0.75 s. Show Pose toggles pose, angle and fit.

### Clean pass

An Outline, Echo or Solid rewards a clean pass when all surviving material fits inside the silhouette and clears the cutting edge at contact. This includes a clean wall crossing worth zero points. Going around a tube, clipping an edge or collecting a standalone pickup gives no pass effect.

An aligned approach compresses the skin slightly over the last 80 ms. At contact the glass flashes toward white, or the cut edge of the porcelain lights up in the approach section’s color. Gellu’s core springs outward at 65 ms. The tips follow about 50 ms later, stirring the pigment as they catch up. The discharge fades within 0.30 s.

A soft band of the same color leaves the obstacle about 0.10 s after contact and moves along the rounded tunnel. Gellu reflects it as it travels. Solid walls can hide the wave until the aperture opens. The response settles within 0.60 s. Camera speed, collision, score and pickup rules stay unchanged.

### Distance test

After clearance, positive distance means outside. Solid cuts above zero. Neon cuts within 0.052 units of zero. Echo adds bands centered at 0.64, 1.28 and 1.92 units outside.

**Project files**

[Goop.cs](../Assets/Gellu/Goop.cs), [GelluGame.cs](../Assets/Gellu/GelluGame.cs), [CleanPass.cs](../Assets/Gellu/CleanPass.cs), [Silhouette.cs](../Assets/Gellu/Silhouette.cs), [CourseView.hlsl](../Assets/Gellu/CourseView.hlsl)

<a id="chapter-06"></a>

## 06. Score, damage, recovery and Best Splats

An intact base body is worth 100 goop. Damage removes score immediately. Regrowth moves existing goop from reserve back into the body, so the score stays constant during repair.

### Following one cut

Set Starting Goop to 110 in the Inspector. A wall takes 16 goop from one side. These figures use goop units and assume enough time between events for each repair.

| Event | Body | Reserve | Missing | Score |
| --- | ---: | ---: | ---: | ---: |
| Before the wall | 100 | 10 | 0 | 110 |
| Just after the cut | 84 | 10 | 16 | 94 |
| Reserve spent on regrowth | 94 | 0 | 6 | 94 |
| Collect a +17 blob | 94 | 17 | 6 | 111 |
| After the next repair | 100 | 11 | 0 | 111 |

The last 11 goop can spread into 11% of a new coat. Without that pickup, six units of the original body would remain missing.

### Accounting in the simulation

One material sample is worth 100 divided by the original sample count. The score counts live samples plus reserve in sample equivalents. Paint available for coats is the reserve left after covering all missing samples, with a minimum of zero.

A score below 0.01 triggers Empty. The displayed number rounds to one decimal, so the HUD shows “< 0.1” for a very small surviving amount. A body can regrow from reserve even if a single impact removed all visible material.

### Score ceilings

Four Outlines and sixteen Echoes offer 20 × 6 = 120. Eleven pickups add 11 × 17 = 187. With the saved start of 100, the arithmetic ceiling is 407. The Inspector allows 100–400 starting goop, raising the test ceiling to 707. These bounds assume every bonus and no cuts.

### Best Splats

A ranked run starts with 100 goop and reaches the final wall in the timed course. The remaining goop is the entire score. Each board holds one to ten entries, ten by default. If the operator lowers the limit, the next qualifying save trims the affected board. When two scores match to one decimal place, the earlier finish stays ahead. Initials may repeat.

The All Time board belongs to the cabinet. Enabling an event adds a second board under that event's name. A single finish can qualify on either or both. Different event names keep separate records. The results show the higher placement, favoring the event in a tie. When both qualify, the gallery lists both ranks. A fixed event seed lets an organizer hold the course constant across attempts.

### Entering initials

About 1.4 to 1.5 s after a qualifying impact, the selected character floats in the center of the screen. Each letter carries the same broad, drifting pools of color as a goop pickup. Pickup Speed, Color Swirl and Iridescence under Obstacle Materials control the ink on both. The floating letters cast no shadow. A tap throws the chosen letter at the wall, where its colors settle into the splat. The neon score at the bottom right uses the silhouette tubes' glass and a continuous glow across the digits and decimal point. The signing screen has no instruction bar or visible countdown.

The player levels the controller and tilts sideways to scroll through A to Z, 0 to 9 and four symbols (`.`, `-`, `!` and `?`). A deeper tilt moves faster. Returning to neutral stops the selection. Tapping either button throws the character onto the upper left of the porcelain wall. Each character spreads just enough on impact to leave a small splat while keeping the strokes legible. Holding either button for 0.55 s undoes the last character.

Names can have one to six characters, with three by default. The final tap submits the name and the gallery highlights the new entry. After 20 s without input the game keeps the confirmed characters and fills empty positions with dashes.

### Splat Gallery

Each ranked finish carries its initials, score, date and course seed. With Save Splat Images enabled, the finished wall becomes the gallery card. Once the last letter settles, the full frame shrinks into its place in Best Splats. The card keeps the exact splat, goop initials at the upper left and neon score at the lower right. Rank and date sit outside the photo. The gallery repeats the initials and score in text so even the smallest entries are readable from across the room.

The top three splats get the most space. A new champion's showcase plays a short replay of the impact, then holds on the signed card. Older photos keep their text labels. Turning off image capture preserves existing images.

**Project files**

[Goop.cs](../Assets/Gellu/Goop.cs), [GoopLayers.cs](../Assets/Gellu/GoopLayers.cs), [GelluGame.cs](../Assets/Gellu/GelluGame.cs), [Course.cs](../Assets/Gellu/Course.cs), [SplatSettings.cs](../Assets/Gellu/SplatSettings.cs), [SplatSession.cs](../Assets/Gellu/SplatSession.cs), [SplatScores.cs](../Assets/Gellu/SplatScores.cs), [SplatInitials.cs](../Assets/Gellu/SplatInitials.cs), [SplatCapture.cs](../Assets/Gellu/SplatCapture.cs)

<a id="chapter-07"></a>

## 07. Body, pose and inertia

Gellu should feel halfway between a lava lamp and thick paint. A soft dome flows into a broad chest and a tapering waist. Rounded bends and small curled tips keep the limbs readable when liquid joins them to the torso.

Each tap cycles **Spread → Straight → Squat → Spread**. Spread extends the limbs into an X. Straight brings the arms alongside the torso and the legs together. Squat lowers the hips, bends the knees outward and raises the forearms.

### Shaping the silhouette

| Body Shape group | What to change and where to check it |
| --- | --- |
| Head and torso | Set crown and base radii, rise, chest and hip size, torso length and taper. Check the continuous shoulder line in Spread. |
| Hips and joins | Hip Lift moves leg roots. Lower Bottom Protrusion to tuck the torso in Squat. Limb Crease separates shoulders and thighs earlier in Straight. |
| Arms and legs | Overall Length scales both sections. Upper and lower lengths locate the joint. Camber bows the limb. Taper, radii and Bend Softness shape its curve. |
| Hands and feet | Tip Length, Radius, Taper and Curl give the ends their distinct nubs. |

### Movement that affects the fit

The saved pose blend takes 0.16 s. Four damped springs respond to actual travel after the position clamp. Limbs trail on acceleration and overtake the torso on a stop. The head and chest yield less. Holding tilt against a screen edge still counts as braking.

Flex Amount is 0.035. Movement Response tunes each region, Follow Through and Damping. The live bend changes contact. Openings use the same authored anatomy in its resting target pose. The rig has 24 tapered segments, four through the core and five per limb.

**Project files**

[BodyShape.cs](../Assets/Gellu/BodyShape.cs), [Silhouette.cs](../Assets/Gellu/Silhouette.cs), [BodyMotion.cs](../Assets/Gellu/BodyMotion.cs), [Goop.cs](../Assets/Gellu/Goop.cs)

<a id="chapter-08"></a>

## 08. Living liquid, cuts and regrowth

A cut should read as a piece of the same liquid pulling loose. The surviving edge flinches locally, attached strands thin and break, and the loose pieces round up as they travel.

### Motion between impacts

Five moving volumes carry internal color through the body. Circulation Speed, Lobe Size, Viscosity and Inertia set the pace and lag. Pigment Depth and Current Fold reveal overlapping currents. Surface Flow and Bounce roll the skin and stretch the tips during pose changes.

Drops can bud from any surviving region, including the face of the liquid. The surface dimples and rebounds as each bead releases toward the camera, carrying its color with it. Shedding sets the average rate. Shedding Variation alternates pauses and bursts.

### The cut sequence

On contact, the game records removed material before redrawing the survivor. It rounds the new edge, applies local recoil and launches a pressure wave. A stain travels with the passing obstacle. Strand Thickness and Elasticity tune the connection until it snaps.

Up to 24 patches move independently. Fragment Variation, Clump Attraction and Satellites control curling, coalescence and small beads. Detached paint shrinks to a point while staying opaque. Flying paint and passive shedding leave the score alone.

### Repair order

After a 0.28 s delay, available reserve restores the waist first, then limb centers, then outer edges. Regrow Time is 1.04 s. Regrowth Pull draws adjacent paint inward. Restored samples participate in fit as they return. Recoil and pressure ripples affect shading and motion only.

**Project files**

[InnerFlow.cs](../Assets/Gellu/InnerFlow.cs), [LiquidMotion.cs](../Assets/Gellu/LiquidMotion.cs), [PaintWaves.cs](../Assets/Gellu/PaintWaves.cs), [CutPaint.cs](../Assets/Gellu/CutPaint.cs), [Breakaway.hlsl](../Assets/Gellu/Breakaway.hlsl), [Shedding.hlsl](../Assets/Gellu/Shedding.hlsl), [Pigment.hlsl](../Assets/Gellu/Pigment.hlsl)

<a id="chapter-09"></a>

## 09. Pickups and growing layers

The floating blobs show every ink Gellu can carry. A collected blob stretches and sinks into the patch of skin that caught it, following that spot even as Gellu moves or turns. Over 0.42 s it narrows into a bead, flattens and sends a ripple through the surface. The score updates at contact.

Missed blobs continue toward the camera and fade at the same rate as passing neon gates. **Foreground Blur** adjusts how far both fall out of focus. This applies to standalone pickups and the smaller center bonuses in Outline and Echo gates.

### A distinct motion for each pickup

Soft lobes merge into a single volume. Each pickup has its own amplitude, tempo and color placement. Gradients swirl slowly over the surface. Its seed and event index keep that identity stable as the pickup moves from the distant view into the active slot.

Under Obstacle Materials, Pickup Size changes the image only. Motion Variation, Iridescence and Color Swirl shape the surface. Set Pickup Motion to zero to isolate the flowing pigment. Set Pickup Speed to zero to freeze both motion and color.

### When the extra paint arrives

Every 100 surplus goop buys a full coat. The inks run from orange through yellow, mint, blue and pink, then cycle. A new deposit can seed a second pool without displacing the first. Coats wait for core repair. On an intact body a fresh +17 takes about 0.63 s to spread after a 0.095 s delay. A full coat takes 1.45 s.

The lip dips at the join, rolls over a rounded crest and settles above the earlier skin. Outer layers lag more in a turn and curl back at a cut. Edge Roll, Drift, Inertia, Pickup Response and Cut Curl tune this behavior.

### Thickness changes the challenge

The saved Thickness is 1.241. The first full coat adds about 0.021 units of radius. Later coats add progressively less, approaching 0.104 units total. Expansion follows wet areas. New repairs recover thickness over 0.56 s. The opening stays fixed.

**Project files**

[Pickup.hlsl](../Assets/Gellu/Pickup.hlsl), [PickupMotion.cs](../Assets/Gellu/PickupMotion.cs), [Absorption.hlsl](../Assets/Gellu/Absorption.hlsl), [GoopLayers.cs](../Assets/Gellu/GoopLayers.cs), [LayerMotion.cs](../Assets/Gellu/LayerMotion.cs), [Coating.hlsl](../Assets/Gellu/Coating.hlsl)

<a id="chapter-10"></a>

## 10. Camera, tunnel and materials

Perspective is the primary view. The tunnel should convey the speed of the fall while the player can still judge the exact opening at contact.

### Frame of reference

The camera looks down from positive Y onto the XZ play plane. A 40° vertical field of view and Plane Spacing of 1.177 put gates about 15.3 units apart. Scenery banks up to 3° and uses 0.65 parallax. The player and the impact guide stay aligned.

Perspective projects the active gate and up to three following obstacles. Bend offset falls with the square of remaining progress. Scale reaches one at contact. P switches to Orthographic without resetting the run. Both views show the departing obstacle.

### Light and depth

A rounded rectangle defines the tunnel and the outside of each porcelain wall. Corner Radius is 0.63. Corner shading and distance fog give depth. Each solid divides the tunnel into sections. A separate seeded shuffle cycles eight palette colors at 6 s per color. A zero interval holds the colors.

In Perspective, each wall, the floor and the ceiling light the parts of Gellu facing them. A hand reaching toward the wall can be brighter than the shoulder. As the skin rolls, the camera sees reflections of different parts of the rounded tunnel. The same response follows coats, shed drops and torn paint. At a solid divider the outer curves pick up the next room before the broad front does. The finish light takes over as the body transfers onto the wall.

Under **Tunnel Lighting**, **Body Reflection** blends from the original studio lighting at 0 to the four tunnel surfaces at 1. Raising it toward 2 boosts the light. **Body Gloss** adjusts the moving highlights independently, from 0 for soft light alone to 2 for stronger glints. Both default to 1. Brightness scales the light and Glow Width sets the transition distance. The Body and Orthographic views retain studio lighting. Neon spill is independent. These controls affect appearance only.

### What crosses the camera

Each section has one stable neon swatch, independent of the cycling tunnel palette. **Neon Color** sets the opening and practice color. **Neon Section Colors** advances after each solid wall. The wall's own guide uses the approaching section's color. All Echo rings, reflections and spill follow their tube's swatch, including during foreground blur.

The guide uses solid color without an edge shadow. Each rounded dash covers one third of a repeat, including its caps. The gap takes the other two thirds. The physical glass stays continuous and its halo is harmless.

Gellu hides approaching tubes. Once he passes through an Outline or Echo gate, the glass crosses in front of him and the next guide. The bright core blocks the view, the glass jacket lets some color through, and both soften toward the lens. A detached drop can pass in front of the tube if it travels closer to the camera.

Glazed porcelain receives the section color and a contact shadow along the seam. A continuous neon tube sits on the porcelain side of the cutout in the approaching section’s color. It follows the opening as it stretches, rebounds once and accelerates outward until clear, within 0.9 s. The ceramic stays opaque. The rim leaves the original clearance and damage rules intact.

When Gellu clips the porcelain, the severed paint leaves a wet imprint where it struck. Pools spread into tapered streaks and droplets, carrying the colors of the lost layers. The splat stays on the moving wall as the opening expands. A clean pass leaves the glaze clear.

**Project files**

[FlightCamera.cs](../Assets/Gellu/FlightCamera.cs), [FlightPath.cs](../Assets/Gellu/FlightPath.cs), [TunnelLighting.cs](../Assets/Gellu/TunnelLighting.cs), [Tunnel.hlsl](../Assets/Gellu/Tunnel.hlsl), [TunnelSurface.hlsl](../Assets/Gellu/TunnelSurface.hlsl), [ObstacleMaterials.hlsl](../Assets/Gellu/ObstacleMaterials.hlsl), [WallSplat.hlsl](../Assets/Gellu/WallSplat.hlsl)

<a id="chapter-11"></a>

## 11. The final splat

The last 2.8 seconds are a chance to compose the image. The player can turn, change pose or move sideways to influence the throw of the paint. Missing material stays visible in the splat.

### Transfer from body to wall

On the last movement update, capture the surviving body, position, angle, incoming flow and seed. The skin and the first spreading sheet share a contact clock, so the body appears to flatten into the wall. The splat center settles within ±2 horizontally and −0.72 to 0 vertically in wall units, keeping extreme hits in frame.

The outermost coat lands first and reaches farthest. Full coats land 0.036 s apart. A half coat halves that interval. The base ink lands at the center and keeps the most recognizable silhouette. The pooled areas nest. Individual jets can cross the boundary of another color.

### How the paint settles

The impact sends a wave through thick sheets. Heavy lobes carry the longest throws. Shorter fingers pull back along their paths, neighboring drops merge and the paint settles with a slight jiggle. The ends stay anchored to the ceramic.

### What determines the result

The splat uses surplus after repair commitments. A partial coat shares spray with the previous ink. Final Splat Spread controls the distance between colors from 0.25 to 2. The saved scene uses 2. A value of 1 restores the original spacing. This changes only the image.

The result banner appears after 0.45 s plus 0.036 s per surplus coat equivalent. The score is fixed at impact. The splat renderer supports eight impressions, enough for the maximum test start and every pickup.

**Project files**

[FinalPrint.cs](../Assets/Gellu/FinalPrint.cs), [FinalPrint.hlsl](../Assets/Gellu/FinalPrint.hlsl), [PrintDistance.cs](../Assets/Gellu/PrintDistance.cs), [LiquidCanvas.cs](../Assets/Gellu/LiquidCanvas.cs), [Liquid.hlsl](../Assets/Gellu/Liquid.hlsl)

<a id="chapter-12"></a>

## 12. Ceramic relief and finish light

The wordmark is part of the wall. Paint travels across the raised faces and gathers at their edges. A shared light makes the height of the letters and the thickness of the wet paint visible.

### Physical proportions

The face is 14.2 units wide. GELLU spans 10.65 units, centered at 75% of the width. The relief projects 0.71 units, equivalent to six inches on a ten-foot wall. The same ceramic covers the field and lettering. The relief affects the splat, with no effect on score.

### Adjusting the light

The saved scene assigns a warm point light named Finish Light with range 23. Move it in world X and Z across the wall. Positive Y lifts it toward the camera. A spot light also uses its aim. Rotate a directional light to change the incident angle.

The light controls color, intensity and shadow mode. Under Finish Lighting, Emitter Radius is 1.15 and affects soft shadows. Indirect Fill is 0.26. If the reference is empty, the preview uses an upper-left source and Play Mode creates its equivalent.

### How the shadows work

Unity sees one presentation quad. A shader pass captures paint height and footprint distance in a 1,024 × 576 wall-space texture. The wall and paint shaders use the same scene light and relief to evaluate visibility, highlights and fill. A paused splat can be relit from the stored surface.

After editing `Art/gellu-type.svg`, run `python Tools/bake_gellu_type.py` from the project root. Keep the regenerated `GelluType.png` with the source art.

**Project files**

[FinishWall.hlsl](../Assets/Gellu/FinishWall.hlsl), [FinishLighting.cs](../Assets/Gellu/FinishLighting.cs), [FinishLighting.hlsl](../Assets/Gellu/FinishLighting.hlsl), [Field.shader](../Assets/Gellu/Field.shader), [Art/gellu-type.svg](../Art/gellu-type.svg), [Tools/bake_gellu_type.py](../Tools/bake_gellu_type.py)

<a id="chapter-13"></a>

## 13. Preview, tuning and presets

Select Main Camera, open Gellu Game and choose Open Animated Preview in Edit Mode. Dock the preview beside the Inspector. Changes to the Inspector can become scene defaults. The preview keeps its own pose, camera, paint and test damage.

| View or action | How to use it |
| --- | --- |
| Body | Pick a pose. Still centers Gellu. Drag mode moves the body. In Still or Auto, drag to tilt X and Y. Z turns in the play plane. Scroll to zoom. Reset View returns to the front. |
| Flight | Perspective and Orthographic loop from the first bend. Auto repeats a 4.2 s movement pattern. Left-drag takes over. P compares lenses. Seed 0 uses 1 in the preview. Ordinary crossings leave preview goop unchanged. |
| Pickups | Compare Catch Pickup with Miss Pickup. Drag just after contact to see the blob follow Gellu. Neon Pass shows the smaller center bonus. |
| Porcelain | Compare Wall Pass with Wall Hit at quarter speed. Wall Hit cuts preview goop and splashes it onto the departing wall. |
| Time | Pause to compare the same instant or choose quarter speed to inspect detachment. Flight dragging still works when paused. |
| Deposits | Right-click the body with X and Y at zero to deposit 17 at a chosen spot. Z rotation is fine. The +17 and +100 buttons use repeatable sites at any angle. |
| Damage | Test Cut or Replay Cut isolates detachment. Regrow supplies repair paint. Reset Goop clears damage and restores Starting Goop. |
| Splat | Test Splat captures the current pose. Add goop to replay with more paint. Pause to adjust light or spread. Replay Splat repeats the impact. Back resumes the previous view. |

### Gallery tools

Under High Scores in the Main Camera Inspector, preview the Splat Gallery or generate sample scores in memory. Sample entries never enter the real standings. Export a board to CSV to keep event results. Clearing a board requires confirmation and leaves scores on the other boards intact.

### What gets saved

Body Shape presets store anatomy. Liquid presets store Flex Amount, Movement Response, Goop Layers including Final Splat Spread, Internal Flow, Base Ink, Surface Flow, Bounce and Shedding. Mix these groups independently. Camera, tunnel, obstacles, finish light, course, input and High Scores settings belong to the scene. The standings and their images persist locally outside the project. The game keeps a backup of the standings. Copy the full Saved scores folder to move splats and replays to another machine.

### Keeping a look

Choose Add Preset, enter a name and select Save Preset. Save Changes updates a custom entry. Reload discards local edits to that group. Rename changes its label. Built-ins are read-only.

Preset saves survive Play Mode. To keep an experiment as the startup look, save each changed group, stop playback, load those presets in Edit Mode and choose Save Scene or Ctrl+S.

**Project files**

[Editor/GelluGameEditor.cs](../Assets/Gellu/Editor/GelluGameEditor.cs), [Editor/SplatGalleryWindow.cs](../Assets/Gellu/Editor/SplatGalleryWindow.cs), [Editor/GelluPreviewWindow.cs](../Assets/Gellu/Editor/GelluPreviewWindow.cs), [Editor/GelluStudio.cs](../Assets/Gellu/Editor/GelluStudio.cs), [Editor/GelluPresets.cs](../Assets/Gellu/Editor/GelluPresets.cs), [ProjectSettings/GelluPresets.asset](../ProjectSettings/GelluPresets.asset)

<a id="chapter-14"></a>

## 14. Runtime and rendering

The project uses Unity 6000.7.0f1, Universal Render Pipeline 17.7.0, Input System 6.7.0 and an IMGUI overlay. The single build scene is `Assets/Scenes/Gellu.unity`. Main Camera owns GelluGame and its field shader reference.

### One frame, from input to pixels

| Stage | Responsibility and data passed forward |
| --- | --- |
| 1. Advance | GelluGame.Tick reads TiltInput, updates movement and pose, spends repair reserve and checks the clock. Cross resolves a timed contact on the current geometry. |
| 2. Place samples | Silhouette defines tapered segments. Goop tracks samples in their local frames, preserving missing regions, rest coordinates and coating order through a pose change. |
| 3. Resolve contact | Goop.Evaluate transforms live samples into the gate frame. Keep the opening in its target rest pose. RecordCut saves the removed sample field before it is overwritten. |
| 4. Build the skin | LiquidCanvas rasterizes a 384 × 384 atlas spanning 6.4 units. Two density passes smooth coverage. A separate 64 × 64 pressure grid follows the material through deformation. |
| 5. Draw | LiquidMotion samples the updated skin for attached drops. Field.shader combines the course, body and loose paint on the XZ quad. The HUD is drawn separately. |
| 6. Freeze the splat | CapturePrint builds a distance field from the survivor once. The splat pass updates height during settling and reuses the map for lighting changes. |
| 7. Rank the finish | SplatSession checks eligibility and placement. With image capture enabled, SplatCapture samples the finished wall without the HUD. Confirming initials or timing out saves one entry across qualifying boards. |

### Changes that must stay in sync

Keep segment count, tapered distance, joint blending and tube spacing aligned between C# and the gate shaders. Match new coat height in GoopLayers and Coating. The front atlas already contains this expansion. Applying it again would make the visible edge disagree with the cut.

Runtime and Studio own separate canvases. Keep both shaders aligned on texture bindings and the Density and PrintHeight passes. The tilted Body view uses StudioVolume for inspection. TitleScreen reuses a separate canvas for its five actors and releases it after the merge.

**Project files**

[LiquidCanvas.cs](../Assets/Gellu/LiquidCanvas.cs), [Field.shader](../Assets/Gellu/Field.shader), [LiquidField.hlsl](../Assets/Gellu/LiquidField.hlsl), [CourseView.hlsl](../Assets/Gellu/CourseView.hlsl), [Editor/GelluPreview.shader](../Assets/Gellu/Editor/GelluPreview.shader), [StudioVolume.hlsl](../Assets/Gellu/StudioVolume.hlsl), [Docs/AI/UnityProjectContext.md](../Docs/AI/UnityProjectContext.md)

<a id="chapter-15"></a>

## 15. Validation and open decisions

Use a fixed seed and a 16:9 Game view for comparisons. The checks below describe what to verify after a change. Physical controller feel still needs a cabinet session.

### Opening and building

On Windows, run `Open-Gellu.cmd` or open the project in Unity Hub. Choose Gellu → Open prototype. Run Gellu → Run gameplay checks in Edit Mode to include the preview tests. The checks cover game rules, score storage, initials entry, shader imports, presets, motion, layers, cuts, title and finish lighting.

Gellu → Build Windows prototype runs validation first and builds the single scene for Windows x64 at `Builds/Windows/Gellu.exe`. Keep the full player output together. Builds and Unity’s generated cache and log folders stay out of version control.

| Manual check | Expected observation |
| --- | --- |
| Start and practice | Space enters the saved Straight Outline at (1.5, 0), 0° and 0.21 clearance. It waits indefinitely with no cuts or rewards. Enter starts a fresh course. |
| Controller | Test each face separately. Tap to change pose, then hold and tilt to 30° on screen. Release, level the box and steer. The pose and angle should stay fixed. Hold again at neutral to return upright. |
| Fit and timing | Graze the first tube, then repeat cleanly over center. Compare the loss with +6. A standalone pickup gives +17. A wall removes every exposed region. |
| Mass and motion | Compare 100, 150 and 200 starting goop. Stop at the screen edge. The limbs swing through. A broader coat reduces clearance. Passive shedding leaves the score alone. |
| Splat and light | Compare one and several inks across a letter edge. Move the lamp while paused. Shadows should follow the source. Changing spread preserves score. |
| Recovery and retry | Lose focus mid-gate and resume. Check the same gate restarts. Retry after both Out of Goop and Final Splat. Each retry goes directly to calibration. |
| Initials | Check the centered liquid character and bottom-right neon score. Tap twice in quick succession and undo once. Verify that the characters land in order at the upper left, the remaining character stays legible and the last tap shows its impact before the gallery opens. |
| Best Splats | Finish a standard course and sign it. Check that the full wall shrinks into the correct slot with all letters landed and the neon score visible. Verify the same card survives a restart. Repeat with 150 starting goop and check both boards stay unchanged. |
| Cabinet and event | Set a named event and fixed seed. Check two retries use the same route. Leave the initials screen idle and check the remaining spaces become dashes. Wait for attract mode, then use either button to interrupt it. |

### Decisions still open

Check tap timing, neutral drift, rotation sensitivity and HUD legibility on the cabinet. Decide whether the neutral warning should describe the reset or offer a way to recalibrate in place. If entering the Get Tilted jam, confirm eligibility for the AI-assisted prototype with the organizers.

**Project files**

[Editor/GelluChecks.cs](../Assets/Gellu/Editor/GelluChecks.cs), [Editor/SplatChecks.cs](../Assets/Gellu/Editor/SplatChecks.cs), [Open-Gellu.cmd](../Open-Gellu.cmd), [ProjectSettings/ProjectVersion.txt](../ProjectSettings/ProjectVersion.txt), [Packages/manifest.json](../Packages/manifest.json), [README.md](../README.md)
