# Gellu

Local Unity 6000.7.0f1 URP prototype for the Get Tilted controller. Double-click **Open-Gellu.cmd** from the project folder on Windows. Alternatively add this folder in Unity Hub, choose **Gellu > Open prototype**, and press Play.

## First test

Click the blue triangle for the fit test or the red hexagon to start the timed course. Release the button and hold the box still for one second. The default assumes the blue triangle is wired to left click and the red hexagon to right click. Change **Main Camera → Gellu Game → Input → Swap Buttons** if needed. The stock firmware expects the board flat with USB facing away. Try a shallow angle first. A neutral warning means the controller is already sending close to full movement on one axis.

| Action | TiltBox | Mouse | Optional keyboard |
| --- | --- | --- | --- |
| Move | Tilt | Move | Arrows |
| Cycle spread → straight → squat | Blue triangle | Left click | Space |
| Turn in place | Hold red hexagon and tilt sideways | Hold right and move sideways | Left Shift and arrows |
| Start course or return to practice | Hold both for 0.85 seconds, release and hold still | Both buttons | Enter or hold Shift and Space |
| Start fit test | Blue triangle | Left click | Space |
| Start course directly | Red hexagon | Right click | Enter |
| Retry course | Either button | Either button | Enter |

The firmware sends relative mouse motion. The game subtracts the neutral motion rate, filters it, applies a dead zone and converts it to velocity. There is no raw orientation or freefall channel. Rotation uses angular velocity and holds the last angle when released. Escape releases Unity's cursor lock in the editor. Use the editor Play control to stop.

## What to test

In practice, edit **Target** on Main Camera while playing. Try 0.2 clearance, then 0.1. The thin guide marks the opening at impact. The approaching contour expands to meet it. Fit reports the fraction of surviving material inside, while outline damage counts only material struck by a line. Try **Echo** to see three damaging offsets. The faint rectangular frames are harmless. Each run shuffles six bends after the intro. Set **Bend Strength** to zero to test the straight version. Toggle **Show Pose** to compare the HUD.

Move sideways and stop at the screen edge. The limbs should trail, swing forward and settle even if you keep tilting. Fit and cuts follow the bent body. The opening keeps its resting shape.

Hold both buttons to start a 40-event course lasting 88.65 seconds. Follow the progress bar at the top. Clear an outline cleanly while covering its center for 6 goop. Standalone green pickups restore 17. Solid walls remove everything outside. The base tier holds 100. Extra paint restores missing cells first, then colors the surviving body. At zero you lose. The last plane stamps the surviving score. Set **Starting Goop** to 150 to test half a paint tier. **Seed** 0 varies each run. Other values reproduce a route.

## Tune the body without a controller

1. In Edit Mode, select **Main Camera > Gellu Game** and click **Open Animated Preview**. Dock the window beside the Inspector.
2. Try **Straight**, **Squat** and **Spread**. **Still** centers Gellu. Choose **Drag** to move him and release to stop, or **Auto** to repeat starts, turns and stops. **Pause** freezes the motion for tuning. Resume to drag again.
3. In **Still** or **Auto**, drag to tilt X/Y for a volumetric view. Use Z to turn in plane and scroll to zoom. **Reset View** returns to the centered front view with game shading. Edit **Body Shape**, **Movement Response** and **Internal Flow** in the Inspector. Preview movement, rotation, pose and test damage stay in the window.
4. Click **Save Scene** or press **Ctrl+S** to keep these settings as the game's starting values.

### Save and mix presets

**Body** stores proportions. **Liquid** stores Flex Amount, Movement Response, internal flow, ink, surface flow, bounce and shedding. Loading either leaves the other alone. Try **Compact** and **Long-limbed** with the same liquid.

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

In Edit Mode, choose **Gellu → Run gameplay checks** to test core rules, shader imports, preset compatibility, pigment transfer, surface rebound and regrowth. **Gellu → Build Windows prototype** first validates, then builds the scene to **Builds/Windows/Gellu.exe**. For controller testing, use a 16:9 Game view. No keyboard is required. This is an AI-assisted local prototype. Confirm eligibility with the jam organizers before submitting.

[Jam rules](https://itch.io/jam/get-tilted) · [Controller firmware](https://gist.github.com/josephowen/364835b2144b28b694356a81764a4c99)
