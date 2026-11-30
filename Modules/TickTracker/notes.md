TickTracker, packaged as a module for KoStrap. The launcher downloads this file itself and checks it against a SHA-256 built into the launcher, so there is nothing to install by hand.

Fewer lag spikes (4.4.0). In menus and the shop TickTracker could take a green panel for the health bar, lose it, and copy the whole game window again and again looking for the real one.
- it remembers where the real health bar sits (once it has healed on the rhythm twice) and searches just that spot; the whole window is only copied after the bar has been missing from there for 20 seconds, then every 6 seconds at most
- before the spot is learned it tries the bottom middle of the game first, and the whole window every 2 seconds at most
- between heals it looks at the bar 8 times a second, not 20; around every expected heal it still looks 20 times a second, so ticks are timed as before
- troubleshooting pictures are saved far less often

Tested in simulation only (whole-window copies fell from 43 to 5 in a session with two menu visits, and tick timing was the same to a hundredth of a second), not yet in a real game.
