TickTracker, packaged as a module for KoStrap. The launcher downloads this file itself and checks it against a SHA-256 built into the launcher, so there is nothing to install by hand.

Lighter on your game (4.3.1). Every look at the health bar is a copy of the screen, and 60 of those a second could make the game micro-stutter.
- looks at the health bar 20 times a second (was 60); the badge shows whole seconds, so the countdown is as right as before
- searches only the Roblox window for the health bar, not every monitor
- while there is no health bar for a while (a menu, the Trade Realm) it searches every 2 seconds rather than every 0.7

Tested in simulation only (the countdown moved by about a hundredth of a second), not yet in a real game.
