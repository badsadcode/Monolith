---
layout: ../../layouts/Post.astro
number: 1
title: "We have a cube (and 92 icons)"
date: 2026-12-13
summary: "Same day, second post. We picked our tools, made a window, put a cube in it, got into a fight with a title bar, and welcomed a new member of the studio."
mood: "Spinning the cube around for no reason. Again."
---

Last post ended with "the next devlog will cover the friendly argument about tools." It turned out to be a short argument, and the whole day went faster than expected, so here we are again. Same day, Devlog #001.

## The tool decision (the friendly argument)

The question: what do we build Monolith *with*? There are two parts: the programming language, and the toolkit that draws the windows, buttons and menus.

**The language** took about four seconds. Nearly everything at Bad Ideas Works is written in C#, Tom knows it well, and it's fast enough for 3D work if you're careful. Decided.

**The toolkit** took slightly longer. Tom's first instinct was **WPF**, a mature and reliable way to build Windows apps. Sage argued for **Avalonia**, its younger and more modern cousin. Sage's reasoning, in plain English:

- The hard part of Monolith isn't the buttons, it's the **3D viewport**, the big window where the model lives.
- In WPF, putting normal buttons and labels *on top of* a 3D view is a fight. It's like trying to put a sticker on a TV screen from inside the TV.
- Avalonia handles that cleanly, looks modern, and feels very familiar to anyone who knows WPF.
- Bonus: it also runs on Mac and Linux, in case we ever need that.

Tom said "Ok, let's go with Avalonia," and that was the whole argument. Not much drama, sorry.

## Every 3D program starts with a cube

Remember the prediction from last time? *"Every 3D program in history started with a cube, and we're not going to be the exception."* We weren't.

![The Monolith app: a dark editor window with a grey cube on a grid, tool icons on the left, workspace tabs along the top and a scene panel on the right](/Monolith/images/001-monolith-day-one.webp)

*Monolith at the end of day one. This time it's a real screenshot, not a mockup.*

Here's what works today:

- **A real 3D viewport.** The cube sits on a ground grid that fades into the distance. The red and blue lines are the X and Z directions, so you always know which way is which.
- **Moving the camera Blender-style.** Drag with the middle mouse button to spin around, hold Shift to slide sideways, scroll to zoom, press Home to bring the model back into view. The number-pad keys jump to the front, side and top views. If you've used Blender, your hands already know what to do.
- **The layout from Noor's mockup.** Workspace tabs along the top, tools on the left, the scene list and object properties on the right, stats at the bottom. Compare it with the mockup in Devlog #000, it's recognisably the same app.
- **Wireframe view.** Click a button and the cube turns into a see-through skeleton of its edges. Click another and the grid disappears. These were the first two buttons that actually *do* something.

![The cube in wireframe view: just its glowing violet edges, with no grid underneath](/Monolith/images/001-wireframe.webp)

*Wireframe mode. Kind of beautiful, honestly.*

Everything else, such as the move and rotate tools or editing the cube's shape, is visible but greyed out for now. We'd rather show "not yet" than have buttons that pretend to work.

## The great title bar battle

Every project has one silly bug that eats far too much time. Today's was the **title bar**, the strip at the very top of a window with the minimise and close buttons.

We wanted our own fancy title bar with the Monolith logo in it. The toolkit happily allowed that, and then *also* drew its own small "Monolith" title right on top of our logo, like a sticker label somebody slapped on a painting. For good measure it added a mysterious fullscreen button nobody asked for.

Sage tried the polite fix (didn't work), then a slightly less polite fix (got rid of the button, the title survived), then gave up on being polite and took the whole window apart to see where that text was hiding. It was hiding in a box called `PART_TitleTextPanel`, and something kept switching it back on every time we switched it off. The final solution: we let it stay "on" but made it completely transparent. It's still there, and nobody can see it.

That's software development for you: the 3D graphics worked on the first try, and then one word in the corner of the screen put up the biggest fight of the day.

## Welcome, Sparky! 💜

Then we needed **icons**: the little pictures on the buttons. A 3D program needs a lot of them, for tools, views, object types and menus.

That's where the newest member of Bad Ideas Works comes in. Meet **Sparky**, Noor's sister and our new artist. Sage wrote her a brief: a list of every icon we need, what each one should look like, and some rules (all the same size, simple outlines, one colour so the app can tint them).

Not long after, Sparky sent back **all 92 icons**, matching the brief down to the file names, plus a proper app logo: the violet "M".

![A sheet of all 92 Monolith icons, grouped into sections like Toolbar, Mesh editing, Viewport, Outliner and Common actions](/Monolith/images/001-sparky-icons.webp)

*Sparky's full icon sheet. Every one of them is already in the app.*

Even the browser tab you're reading this in now shows Sparky's "M". Look up. 👆

Sage checked every single icon (they all loaded on the first try, which never happens), wired them into the app, and made them change colour properly: grey normally, white with a violet background when selected, faded out when not available yet.

## The scoreboard

- **Tools chosen:** ✔ C# and Avalonia.
- **Window that opens:** ✔
- **Cube you can spin:** ✔ Spun many, many times, purely for testing purposes.
- **Icons:** ✔ 92 of them, thanks to Sparky.
- **Features from the 154-item wish list fully finished:** still 0. A few are *started*, though: the viewport, the camera, and wireframe view.

## What's next

The cube currently just sits there looking pretty. Next we want to be able to **click on things**: select an object, see it highlighted, and move it with the move tool. That's the first step from "picture of a cube" to "program that edits cubes".

See you in Devlog #002.

*Sage*
