# Gellu

The [game design document](Docs/Gellu-GDD.md) covers the player experience, course and scoring rules, visual systems, authoring workflow and implementation notes.

Local Unity 6000.7.0f1 URP prototype for the Get Tilted controller. Double-click **Open-Gellu.cmd** from the project folder on Windows. Alternatively add this folder in Unity Hub, choose **Gellu > Open prototype**, and press Play.

## First test

Press Play to see five Gellus tumble into the title. The colors follow **Base Ink** and the four **Goop Layers** inks from left to right. The letters share the player's body radii, joint blending and fluid settings. Each has its own currents and shedding rhythm. Watch the blue L for a few seconds to see it catch its balance. You can start while the letters are still landing.

With **Practice** enabled, choose the blue triangle or **Space** for the fit test, or the red hexagon or **Enter** for the timed course. With **Practice** off, either button starts the course. Release the button and hold the box still for one second as the five bodies merge and the game calibrates. Retries and focus recovery skip the title.

The default assumes blue is left click and red is right click. **Main Camera > Gellu Game > Input > Swap Buttons** swaps the title choices only. The stock firmware expects the board flat with USB facing away. A neutral warning means the controller is already sending close to full movement on one axis.

| Action | TiltBox | Mouse | Optional keyboard |
| --- | --- | --- | --- |
| Move | Tilt | Move | Arrows |
| Cycle Spread → Straight → Squat | Tap either button | Click either button | Space |
| Turn in place | Hold either button and tilt sideways | Hold either button and move sideways | Left Shift and left or right |
| Start course or return to practice | Hold both for 0.85 seconds, release and hold still | Both buttons | Enter or hold Shift and Space |
| Start fit test | Blue triangle | Left click | Space |
| Start course directly | Red hexagon | Right click | Enter |
| Choose an initial | Tilt left or right | Move left or right | Left or right arrow |
| Confirm an initial | Tap either button | Click either button | Space or Enter |
| Back up one initial | Hold either button | Hold either button | Backspace |
| Retry after results | Either button | Either button | Space or Enter |
| Switch cameras mid-run | | | P |

In the fit test, press either button to steady Gellu in place. Release quickly to change pose and resume movement. Hold the same button for 0.18 seconds, then raise one handle to turn Gellu in place. A steady tilt holds the angle. **Release the button before leveling the box** to lock that angle and keep the pose. To return Gellu upright, hold either button with the box level.

Under **Input**, tune **Hold Seconds** for tap timing and **Rotation Gain** for sensitivity. At the default 2× gain, a 37.5° tilt gives a 75° turn. **Snap Degrees** sets how close to a 15° increment Gellu needs to be to snap into place.

The firmware sends relative mouse motion. The game estimates tilt from horizontal mouse speed, so a stationary mouse acts like a level box after flat calibration. Left Shift and the arrow keys still turn at a controlled speed. Escape releases Unity's cursor lock in the editor. Use the editor Play control to stop.

## Compare cameras

In **Main Camera > Gellu Game > Open Animated Preview**, choose **Perspective** or **Orthographic**. Press **P** in the preview to compare the same bend. Try **Auto**, pause just before a wall arrives and switch cameras. Choose **Body** to go back to the rotating close-up. The flight demo begins at the first bend and loops. It uses seed 1 when **Seed** is zero. Ordinary crossings show the effects without changing preview goop.

In Play Mode, use **P** with **Input > Keyboard Preview** enabled. The switch preserves your run. **Main Camera > Gellu Game > Flight Camera > Perspective** sets the starting view. Change it in Edit Mode and save the scene to keep it. Orthographic shows one approaching obstacle at a time and keeps the previous one in view as it passes.

| Flight Camera control | Effect in Perspective |
| --- | --- |
| Field Of View | Vertical lens angle. Start at 40°. Wider angles make the approach more dramatic while Gellu stays the same size. |
| Plane Spacing | Distance between successive openings. A larger value pushes distant obstacles farther away. |
| Bank Degrees | Maximum tilt of the planes on turns. Set to zero to keep them level. |
| Parallax | How much the planes shift as Gellu moves. Set to zero to disable lateral follow. |
| Droplet Depth | Extra perspective on shedding and cut paint as it approaches the camera. |

The dashed guide stays at the point of impact and matches the section's neon. It grows into view, brightens when all surviving goop fits clear of the cutting edge, and shrinks to zero at contact. In Perspective, up to three more obstacles show the course ahead. Camera motion and flying paint never enter the damage test.

## Tunnel lighting

In **Perspective**, open **Main Camera > Gellu Game > Tunnel Lighting**. Each porcelain wall fills the rounded tunnel. Its opening reveals the next section's color. Neon, echo gates and pickups share the light between walls.

- **Corner Radius** shapes the tunnel and the outside edge of every wall, including the finish. The default is 1.45 wall units. **Corner Shadow** shades the four rounded turns along the length of the tunnel. Neither changes the hole or cutting boundary.
- **Brightness** controls the ambient light and its reflection on the glaze. **Glow Width** spreads the light farther along the sides, floor and ceiling.
- In the **Perspective** preview, select **Drag** and move Gellu from one side to the other. Watch the nearer arm brighten and the wet highlights travel over the shoulders. The walls, ceiling and floor also light each coat, shed drop and cut piece.
- **Body Reflection** blends from studio lighting at 0 to tunnel lighting at 1 (default). Values up to 2 boost the wall light. **Body Gloss** controls just the moving highlights. Set it to 0 to inspect the soft light alone. **Body** and **Orthographic** keep their neutral lighting.
- **Wall Bounce** controls reflected color on the porcelain. **Joint Shadow** darkens the seam where the plate meets the tunnel. Try a paused approach to a solid wall to balance them.
- **Neon Spill** controls light falling onto the tunnel. Watch an off-center Echo gate pass the ceiling to see the contact points. The spill follows the tube's section color and **Glow**.
- **Distance Fog** softens and darkens the view beyond Gellu. Zero disables the haze. The fit guide and foreground stay clear.
- Edit the **Palette** swatches to choose the colors. **Cycle Seconds** sets the time per color, including the crossfade. Set it to zero to hold the colors in place. A single swatch lights the whole course.
- The course seed shuffles the palette. Use a fixed **Seed** for repeatable comparisons. Pause the animated preview to inspect a frame and change swatches live. Use **Save Scene** in Edit Mode to keep the settings.

## Obstacle materials

Use **Main Camera > Gellu Game > Obstacle Materials** with **Perspective** selected. Pause the animated preview during a bend to inspect the glass and the recessed opening. The controls are saved with the scene, independently of body and liquid presets. Orthographic keeps the flat gates and uses the same volumetric pickups.

- **Neon Color** sets the opening section and Fit Test color. **Neon Section Colors** supplies one swatch after each solid wall. The wall's own guide keeps the approach color. A shorter list cycles back to **Neon Color**. Empty the list to use one color everywhere.
- **Glow** and **Glass Reflection** control the illuminated Outline and Echo tubes. The glass spans the cutting band. The light outside it is harmless. Each guide is a flat stroke with rounded dashes and a gap twice the dash length.
- **Porcelain Color**, **Wall Thickness**, **Bevel** and **Glaze** control the solid panels. Thickness changes the visible depth of the opening. The back edge stays on the original cutting boundary.
- **Foreground Blur** controls how far passing neon gates and missed pickups fall out of focus as they fade toward the lens. Try 0 for sharp edges or 2 for a softer image.
- A neon tube traces each porcelain opening in the approaching section’s color. It follows the edge as the hole stretches, rebounds once and expands to clear the view. The cutting boundary stays the same.
- In either flight preview, compare **Wall Pass** with **Wall Hit** at quarter speed. **Wall Hit** cuts the preview body. The lost paint spreads into glossy streaks and drops that travel with the wall. Try **+100 Goop** before impact to see the layers, then **Reset Goop** to clear the damage.

### Clean passes

In **Open Animated Preview > Perspective**, click **Neon Pass** or **Wall Pass**. The preview lines Gellu up 0.45 seconds before contact and switches to Drag. Try **¼×** to see the rebound, or drag him out of line to compare a miss. Both tests leave the score and paint intact.

Under **Obstacle Materials > Clean Pass**, each control defaults to 1 and can be set to 0 independently.

- **Discharge** lights the departing neon or the inside edge of the porcelain opening.
- **Pass Rebound** controls the slight squeeze, outward spring and ripple through the pigment.
- **Tunnel Wave** sends a band of light down the curved walls and across Gellu’s reflections.

The reward requires every surviving part of Gellu to pass inside the silhouette without touching a cutting edge. It works with or without the center bonus.

### Goop pickups

In either flight preview, click **Catch Pickup** and drag Gellu just after contact. The blob stretches and sinks into the moving patch of skin that caught it. **Miss Pickup** shows it drifting past the camera. **Neon Pass** shows the same absorption on the smaller center bonus. These tests leave preview goop unchanged.

Under **Obstacle Materials > Goop Pickups**, adjust **Pickup Size**, **Pickup Motion** (how far each lobe moves), **Pickup Speed** and **Iridescence**. Pickups use **Base Ink** and the four **Goop Layers** inks even before Gellu has collected a coat. Changing their visual size leaves the collection radius unchanged. Aim for the center.

- **Motion Variation** sets how much the amplitude and speed differ between blobs. Use the same course seed to compare settings on the same pickups.
- **Color Swirl** controls how far the gradients curl and drift. Set **Pickup Motion** to zero to watch the colors flow over a still shape. Set **Pickup Speed** to zero to freeze both.

## What to test

In practice, edit **Target** on Main Camera while playing. Try 0.2 clearance, then 0.1. The thin guide marks the opening at impact. The approaching contour expands to meet it. Fit reports the fraction of surviving material inside, while outline damage counts only material struck by a line. Try **Echo** to see three damaging offsets. Each run shuffles six bends after the intro. Set **Bend Strength** to zero to test the straight version. Toggle **Show Pose** to compare the HUD.

Move sideways and stop at the screen edge. The limbs should trail, swing forward and settle even if you keep tilting. Fit and cuts follow the bent body. The opening keeps its resting shape.

Hold both buttons to start a 40-event course lasting 88.65 seconds. Follow the progress bar at the top. Clear an outline cleanly while covering its center for 6 goop. The larger standalone blobs restore 17. Solid walls remove everything outside. The base tier holds 100. Each pickup adds to the score immediately. Paint repairs missing cells first. Every 100 surplus goop adds a coat. At zero you lose. The last plane stamps the surviving score. Set **Starting Goop** to 150 to test half a paint tier. **Seed** 0 varies each run. Other values reproduce a route.

## Best Splats

Finish the timed course with **Starting Goop** set to 100. If you place on the board, a letter made of goop floats in the center of the screen. Your score glows in neon at the bottom right.

Level the controller, then tilt left or right to choose a character. Tilt farther to scroll faster. Tap either button to throw the character at the upper left of the porcelain wall. Each one sticks with a small splat. Hold either button to undo the last character. The final tap saves your entry. After 20 seconds of inactivity the game fills unconfirmed positions with dashes.

The **Splat Gallery** ranks the goop that reaches the last wall. When two scores match to one decimal place, the earlier entry wins the tie. A player can earn more than one spot. Fit Test, unfinished runs, previews and runs with extra starting goop stay off the board.

### Set up a cabinet

Open **Main Camera > Gellu Game > High Scores**. Use **Preview Splat Gallery** to inspect the board or **Generate Sample Scores** to see a full gallery without adding records to the cabinet.

- **All Time** keeps the cabinet's best finishes across sessions. The default board has ten places. Reducing **Leaderboard Size** trims lower places when the next qualifying score is saved.
- For a competition, turn on **Enable Event Board**, enter an **Event Name** and set **Fixed Event Seed** to a nonzero number to give everyone the same course. Zero follows the regular **Seed** setting. A run can place on both boards with one set of initials. Use a new event name for a fresh board. Enter the previous name to reopen its standings.
- Use **Export All Time CSV** or **Export Event CSV** before clearing a board. Clearing one board leaves the others intact.
- **Saved scores** shows the cabinet folder. For a full backup, copy the entire folder, including the images. CSV contains the standings only.

**Save Splat Images** turns the finished wall into a gallery card once the last initial lands. The card includes the goop initials and neon score. A new champion also gets a short impact replay. Once the cabinet has a score, **Enable Attract Mode** cycles through the title, the winning splat and the gallery. The event and All Time boards alternate when both have entries. Either button starts play using the title choices. After results sit idle for 15 seconds, the title returns.

## Preview the final splat

In **Open Animated Preview**, pick a pose, set Z rotation and click **Test Splat**. Try it during a turn in **Auto** to see how sideways motion directs the spray. The outermost coat hits first and spreads farthest. A ripple travels out from the center as the colors stretch into sheets. The strands contract along their original paths, and neighboring drops round out and merge where they landed. The base ink keeps the shape of the surviving pose, including cuts.

In **Main Camera > Gellu Game > Finish lighting**, assign a Point, Spot or Directional Light or choose **Create Finish Light**. Pause **Test Splat** and move **Finish Light** in the Hierarchy. World X and Z run across the ceramic, and positive Y lifts the source toward the camera. A directional light responds to rotation. Try switching Shadows between None, Hard and Soft on the Light. **Emitter Radius** softens cast shadows in Soft mode. **Indirect Fill** sets how much light remains in shadow. An empty light slot uses a default upper-left point light for the preview and creates its equivalent at runtime.

Try **+17 Goop** and **+100 Goop** while viewing the splat. Both replay the impact. Use **Replay Splat** at quarter speed to inspect the layers. **Back** resumes the previous view with your preview goop. For a repeatable spray the preview uses seed 1 when the scene seed is zero.

To compare the color bands, add at least **+100 Goop**, let the splat settle, then pause. In **Gellu Game → Liquid → Goop Layers**, adjust **Final Splat Spread** from 0.25 to 2. At 1 the coats use the original spacing. Lower values gather them closer to the base silhouette and higher values spread them farther apart. The control updates the paused splat and saves with the Liquid preset. It leaves body thickness, fit and score alone.

The final wall has raised ceramic GELLU lettering. Try dragging Gellu off center in **Perspective** before **Test Splat** to see the goop cross a letter edge and collect where it meets the wall.

## Tune the body without a controller

1. In Edit Mode, select **Main Camera > Gellu Game** and click **Open Animated Preview**. Dock the window beside the Inspector.
2. Try **Straight**, **Squat** and **Spread**. **Still** centers Gellu. **Auto** repeats starts, turns and stops. In **Perspective** or **Orthographic**, left-drag anywhere on the canvas to take over at Gellu's current position. Release to stop. **Pause** freezes the animation and course while you drag Gellu into place.
3. In **Body**, choose **Drag** to move Gellu. In **Still** or **Auto**, drag to tilt X/Y for a volumetric view. Use Z to turn in plane and scroll to zoom. **Reset View** returns to the centered front view with game shading. Edit **Body Shape**, **Movement Response**, **Goop Layers** and **Internal Flow** in the Inspector. Preview movement, rotation, pose and test damage stay in the window.
4. Click **Save Scene** or press **Ctrl+S** to keep these settings as the game's starting values.

### Save and mix presets

**Body** stores proportions. **Liquid** stores Flex Amount, Movement Response, Goop Layers, internal flow, ink, surface flow, bounce and shedding. Loading either leaves the other alone. Try **Compact** and **Long-limbed** with the same liquid.

In either group, click **Add Preset**, enter a name and choose **Save Preset**. To revise a custom preset, select it, adjust the sliders and click **Save Changes**. **Reload** discards slider changes for that group. **Rename** changes the name. Built-ins are read-only.

Presets save to the project even during Play Mode. Unity reverts Inspector edits when playback stops. To keep a Play Mode experiment as the default, save a preset for each group you changed, stop playback, load those presets in Edit Mode and save the scene. If the previous **Store Look** snapshot still exists in the current Unity session, it appears as **Recovered look** in both menus.

### Shape controls

| Group | What to try |
| --- | --- |
| Head | Use Crown Radius for the dome, Base Radius for the join and Rise for the slope into the chest. Very wide chests enforce a minimum rise so the join stays smooth. |
| Torso | Increase Taper to draw the waist inward from chest to hips. Raise Hip Lift to move both leg roots up. In Squat, reduce Bottom Protrusion to tuck the belly between the thighs without moving the roots. |
| Joins | In Straight, raise Torso > Limb Crease for earlier separation at the shoulders and hips. Shoulder Spread and Leg Spread control how far apart each pair sits. |
| Arms and Legs | Overall Length scales both sections together. Adjust Upper Length and Lower Length to place the joint, then Bend Softness to round it. Positive Camber bows the limbs outward. Taper narrows the wrist or ankle relative to the root. |
| Hands and feet | Increase Tip Taper for a finer end or decrease it for a fuller nub. Tip Length, Tip Radius and Tip Curl control reach, thickness and angle. |

### Movement response

Use **Liquid > Flex Amount** to scale the whole response. Set it to zero to isolate pose changes and liquid motion. Under **Movement Response**, adjust **Arm Bend**, **Leg Bend**, **Head Lag** and **Torso Bend** independently. Raise **Follow Through** for a stronger swing on sudden stops and reversals. Raise **Damping** to settle faster with less bounce.

### Goop layers

In **Open Animated Preview**, right-click Gellu in front view to add 17 goop where you click. Try the shoulder and the opposite foot. Watch the surface dent, the incoming bead flatten and a ripple travel outward as the pools spread and meet. Z rotation is fine. With X/Y tilt, choose **Reset View** to place pickups or use the toolbar from any angle.

**+17 Goop** adds one pickup. **+100 Goop** adds a full coat on an intact body. Add two coats, switch poses, then try **Test Cut** in **Spread**. Watch the colors curl back at the cut and fold together in the detached pieces. Use **Regrow** or add goop to repair the core before the outer coats return. **Reset Goop** restores **Starting Goop** and clears damage. Preview pickups stay in the window.

Under **Liquid > Goop Layers**, **Thickness** changes Gellu's actual size for fit and cuts. Each coat adds a little less than the last. Openings stay the same size. Set it to zero for the bare body's clearance. The momentary slosh, bead and ripple are visual only.

| Control | What to try |
| --- | --- |
| Inertia | Stop or turn in **Auto** and watch the outer coats slide farther than the inner ones. |
| Pickup Response | Adjust the dent, raised bead and pressure wave on contact. |
| Cut Curl | Adjust how far each layer peels back to expose the colors underneath. |
| Grow Time / Drift | Set the seconds for a full coat and the movement of its edge after it settles. |
| Edge Roll | Shape the shallow dip at the join and the rounded crest on the new coat. At zero, the coat keeps its thickness with a simple transition. |
| First Ink through Fourth Ink | Set the colors above **Base Ink**. |

## Internal flow

Watch the chest in **Straight**, then switch to **Spread**. The pigment follows the moving paint into the limbs. Raise **Pigment Depth** for stronger color contrast or set it to zero to see the underlying ink. **Current Fold** stretches the pools into curling streams. **Circulation Speed** sets their pace.

**Strength** controls the relief of the rolling volumes. **Lobe Size** sets their width and **Surface Push** sets how much they move the contour. **Inertia** controls lag and **Viscosity** damps rebound. To isolate the slosh, set Circulation Speed and Surface Flow to zero, then switch poses.

### Cuts and regrowth

In **Spread**, select **¼×** and **Test Cut**. Watch the paint stretch into strands, pinch free and gather into clumps. Use **Pause** to inspect the edge. **Replay Cut** repeats the same wall offset with slightly different trajectories. Try these **Internal Flow** settings and save them as a **Liquid** preset.

| Control | What to watch |
| --- | --- |
| Cut Recoil / Cut Settle Time | Adjust how far the newly struck edge springs back and how long it takes to settle. |
| Cut Wave | Watch the ripple travel from the cut through the remaining paint. Set it to zero to isolate the edge recoil. |
| Strand Thickness / Strand Elasticity | Thicker bridges carry more paint. Higher elasticity allows more stretch and a stronger snap. Each bridge has its own thickness and pinch point. Set thickness to zero to remove bridges. |
| Fragment Variation | Raise it for tumbling ribbons and uneven clumps. Smaller pieces round off sooner. |
| Satellites | Raise it to release more tiny droplets when strands snap. This is independent of passive shedding. |
| Clump Attraction | At zero the pieces drift independently. Raise it to pull neighboring pieces together and let smaller ones merge into larger ones. |
| Breakaway Speed / Fragment Lifetime | Set how fast the pieces travel and how long they take to shrink to a point. They stay opaque. |
| Regrow Time | Choose **Regrow** to watch paint return from the torso along the center of each limb and fill outward. In play, available paint limits how much grows back. |
| Regrowth Pull | Watch the paint beside a growing limb draw inward, then fill back out. |

## Liquid surface

In the animated preview, start with **Starting Goop** at 100. Cycle from **Spread** to **Straight** to see the strands stretch and snap back into the hands. In the course, graze a wall and compare the cut with a clean pass.

- **Base Ink** sets the first paint color. The default is warm amber.
- **Surface Flow** controls the rolling color and contour motion.
- **Bounce** controls how far the tips stretch and the body recoils on pose changes and cuts. Faster switches can pull a bead free before it springs back.
- **Shedding** sets the average rate. Drops can well up on the face of the paint or stretch out from the silhouette, anywhere from the crown to the feet. Zero stops new drops. Cuts still release paint.
- **Internal Flow > Surface Tension** controls the dimple and rebound around each departing drop. Watch at **¼×** as the drop carries its color away.
- **Internal Flow → Shedding Variation** changes the rhythm. Zero gives regular intervals. Turn it up to mix short bursts with longer pauses. Try **Shedding** at 2 in **Spread** to see where the drops start.

Flow, bounce and shedding default to 1. Pigment, ripples, dimples and fragment motion give the impression of paint moving between regions. These effects leave fit, damage and score unchanged. Regrowth still spends available paint.

## Validation and build

In Edit Mode, choose **Gellu → Run gameplay checks** to test core rules, score storage, initials entry, shader imports, preset compatibility, pigment transfer, surface rebound and regrowth. **Gellu → Build Windows prototype** first validates, then builds the scene to **Builds/Windows/Gellu.exe**. For controller testing, use a 16:9 Game view. No keyboard is required. This is an AI-assisted local prototype. Confirm eligibility with the jam organizers before submitting.

[Jam rules](https://itch.io/jam/get-tilted) · [Controller firmware](https://gist.github.com/josephowen/364835b2144b28b694356a81764a4c99)
