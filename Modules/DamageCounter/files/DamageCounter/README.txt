DAMAGE COUNTER 1.0.6 - Creatures of Sonaria
=========================================
by Sonaria Software

A panel drawn like CoS's own currency panels that adds up the damage you deal in the
current fight.

  - It only counts while the game's combat timer is up (the round top-right button
    turned red with its countdown).
  - It goes back to 0 the moment the fight ends.
  - It adds up your own hits only: the upright bright-red numbers. The slanted
    dark-red numbers (damage you take) and green numbers are left out.
  - The total counts up smoothly, no commas.
  - In a fight it looks at the game 10 times a second, the same as the very first
    version. (1.0.1 to 1.0.3 looked 20 times a second, which could make things
    flash on some PCs.)
  - New in 1.0.5: while nothing is going on (no combat timer, no red numbers in
    view) it looks only 5 times a second, because each look copies the whole game
    area and the game can feel that as a tiny hitch. The moment a red number or the
    combat timer shows it is back to 10, so fights are read exactly as before.
  - New in 1.0.6: that quiet-time rate is now 3 times a second, and the counter keeps
    its picture work to two processor cores, so it never grabs the whole processor
    for an instant. What it reads from a picture is exactly the same as before.
    It is still the heaviest of the tools in a fight (each look copies the whole
    game area), so if your game stutters with it on, try a fight with it off.

It only LOOKS. While Roblox is the window in front, it reads the game area off the
screen (like a screenshot), finds your red damage numbers and reads them. It takes a
plain copy of the pixels only, so Windows never has to redraw any other window for it.
While you're tabbed out it pauses. It never reads or changes Roblox's
memory and never sends keys or clicks.


USING IT
  Start DamageCounter.exe (unzip the WHOLE folder first).
  Drag the panel to move it, mouse wheel to resize it, right-click for the menu.
  Your position and size are remembered.


KNOWN LIMITS (FIRST VERSION)
  - It was trained on the top 5 fliers video, not on live play, so expect some misses.
  - Very fast hits of the same number that overlap can be counted as one.
  - Hits that land over a red creature are often missed.
  - Numbers containing a 6 are the weakest (few examples to learn from).
  - The icon is a stand-in until the real one is ready.

If something's off: right-click the panel, "Save debug report". It saves a report and
the last picture of the game it read (with what it read boxed in yellow) in
%LOCALAPPDATA%\DamageCounter. Nothing is uploaded anywhere.


WHAT'S IN THE FOLDER
  DamageCounter.exe     The official Python 3.13 program from python.org (pythonw.exe),
                        renamed and otherwise untouched, so it keeps its signature.
  app\damagecounter.py  THE APP - panel window and menu. Plain text.
  app\dccore.py         THE APP - combat timer check, number finder and reader. Plain text.
  app\dcpanel.py        THE APP - draws the panel. Plain text.
  app\dcwin.py          THE APP - finds and pictures the Roblox window. Plain text.
  app\digits.npz        The digit pictures the reader compares against (taken from real hits).
  app\site-packages\    numpy, Pillow and OpenCV from their official PyPI wheels.
  Everything else is Python's own runtime, as in TickTracker.

  It comes with the Sonaria Software Launcher, which downloads it, checks it and
  starts it when you join Creatures of Sonaria (switch it off on the launcher's
  Creatures of Sonaria settings page).
