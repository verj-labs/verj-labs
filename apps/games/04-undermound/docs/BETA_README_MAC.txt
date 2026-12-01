UNDERMOUND  ·  beta 0.4.0 for Mac
A colony sim inside a living glass ant farm.  Every tunnel you dig, your colony fills.

----------------------------------------------------------------------
INSTALLING
----------------------------------------------------------------------
1. Unzip, then drag Undermound.app into your Applications folder.
2. The first time, double-click it. Because this beta is not yet signed by Apple, macOS
   will say it cannot check the app and will not open it. Click "Done" (or "Cancel").
3. Open System Settings > Privacy & Security, scroll down to "Undermound was blocked",
   click "Open Anyway", and confirm. From then on it opens normally.

   If macOS instead says the app "is damaged", open Terminal and run:
       xattr -dr com.apple.quarantine /Applications/Undermound.app
   then open it again.

Runs on Apple Silicon (M1 and later) and Intel Macs, macOS 11 or newer. Nothing else to
install: .NET is included.

New to the game? Choose "Tutorial: the first spring" on the title screen.
Settings has Resolution and Interface scale if the text is too small or too large.

----------------------------------------------------------------------
CONTROLS (mouse or trackpad)
----------------------------------------------------------------------
Click and drag ........ use the tool (hold Shift to erase)
1-7 ................... Dig, Nursery, Store, Trail, Avoid, Cancel, Look
[ ] ................... brush size
Two-finger click-drag   move the camera (right-drag with a mouse); WASD also works
Two-finger scroll ..... zoom
Look + click an ant ... see what it is doing     F ... follow it     Q ... the queen
Space, + , - .......... pause and speed (1x, 2x, 4x)
J ..................... field journal         R ... rain now      T ... scent trails
F5 / F9 ............... quick save / quick load (on a MacBook: fn + F5 / fn + F9)
Esc ................... menu

----------------------------------------------------------------------
SAVES
----------------------------------------------------------------------
~/Library/Application Support/Undermound/   (colony.sav, lineage.json, settings.cfg)

----------------------------------------------------------------------
THIS IS A BETA
----------------------------------------------------------------------
Not yet tested on a real Mac: please tell us if it does not start, how smooth it runs on your
Mac (and which Mac it is), and anything that confused you. A year is 72 minutes at 1x speed;
Settings > "Short years" makes new colonies' years 36 minutes.
