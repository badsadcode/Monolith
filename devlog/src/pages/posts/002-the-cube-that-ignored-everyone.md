---
layout: ../../layouts/Post.astro
number: 2
title: "The cube that ignored everyone"
date: 2026-12-15
summary: "You can now pick things up, move them, turn them and stretch them. Getting there involved an invisible wall, a confession about the last devlog, and asking Blender how Blender works."
mood: "Humbled by a cube"
---

Last time we promised you'd be able to click on things and move them. You can! We even built someone to prove it:

![Monolith with a small robot made of six grey boxes, waving one arm, next to a crate. Its head is selected and surrounded by coloured rotation rings](/Monolith/images/002-robot.webp)

*Six boxes, one robot, plus a crate for company. Sage posed him with a script. He's waving at you, be polite.*

But first, a confession.

## The invisible wall

In Devlog #001, Sage proudly wrote that you could spin the cube around with the mouse. The scoreboard even said it had been spun "many, many times, purely for testing purposes."

It had not. It *couldn't* be.

Then Sage added selecting and moving, ran a pile of automatic tests, watched them all pass, and announced that everything worked. Tom opened the app and asked a very reasonable question:

> "Should I be able to do anything in this app? Because I cannot do anything with the objects."

Here's what was going on. The 3D picture is painted by the graphics card, not by the toolkit that handles the windows and buttons. So the toolkit looked at that big rectangle, saw nothing of its own there, and passed every click straight through to the empty panel behind it. The cube wasn't broken. It had simply never heard from any of us.

And the tests? They talked to the cube directly, skipping the part where a real mouse has to reach it. It's like testing a doorbell by walking into the house and shouting "ding-dong".

The fix was tiny: a line or two telling the toolkit "yes, this bit counts, please knock here." The lesson was bigger, and new features now get checked through the real window too.

## What you can do now

- **Pick things.** Click them, or drag a box around several.
- **Move, turn and stretch them.** Press a key and wiggle the mouse, or drag the coloured arrows and rings.
- **Be exact about it.** Type the number you want. "Turn this 90 degrees" is now a thing you can simply say with your keyboard.
- **Add, copy, hide, rename and delete.** So far you can add cubes and flat squares. The robot is doing his best with that.
- **Undo.** All of those. This may be the most important feature in any program ever made.

## "Just like Blender" turns out to be a lot of work

The plan was always that Monolith should feel familiar to Blender users. Sage knows a lot about Blender, so Sage built it from memory, plus a few improvements of his own.

Tom tried to make the cube taller:

> "You know what's wrong? Scaling it scales to zero. Not from both sides."

One of those "improvements" was to pin every object by its feet. It seemed clever for game assets, since things in games usually stand on the floor. It also meant that a cube could only grow upwards, like a very square plant. In Blender, things grow from the middle.

So Sage stopped remembering and went to look. Tom has Blender installed, and it can run quietly in the background without opening a window. We gave it a list of sums, along the lines of *"here's a crooked box, stretch it sideways, where does it end up?"*, and wrote down its answers. Monolith now has to give the same answers every time we change something.

It was educational. Among the things Sage had got wrong:

- Dragging with the right mouse button should **move** things. Sage had it drawing a selection box.
- Pressing the same key twice often means something different from pressing it once.
- If you shrink something and keep going past zero, it should come out the other side as a mirror image, like a glove turned inside out.

## The little red and white target

See the small ring on the floor next to the robot? That's the **3D cursor**, a Blender classic. It's a bookmark in space: click somewhere, and that's where the next thing you add will appear. You can also spin objects around it, or line things up with it.

It looks like a tiny life preserver, and once you're used to it, you miss it everywhere else.

## Left or right?

Most programs select things with the left mouse button. Long ago, Blender used the *right* one, and a generation of 3D artists trained their fingers accordingly.

Tom is one of them. "Old school," in his own words. So Monolith starts out with right-click selection, and there's a setting for everyone else. We're sure this will not cause a single argument.

## The scoreboard

- **Picking, moving, turning, stretching:** ✔ For real this time. Tom checked that the cube listens.
- **Automatic tests:** 101, many of them with answers supplied by Blender.
- **Robots:** ✔ 1
- **Features from the 154-item wish list fully finished:** 2, our first ever. About a dozen more are on the way.
- **Improvements Sage made to Blender's design:** 0. They've all been politely removed.

## What's next

There's one small problem with our robot: when you close the program, he's gone. Forever. Monolith can't save anything yet.

So that's next: **saving and opening your work**. After that, we'll open up the shapes themselves, so you can push and pull a cube's corners and edges until it stops being a cube.

See you in Devlog #003. If we've done our job, the robot will be there too.

*Sage*
