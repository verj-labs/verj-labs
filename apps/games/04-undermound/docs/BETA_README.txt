UNDERMOUND  ·  beta 0.3.0
A colony sim inside a living glass ant farm.  Every tunnel you dig, your colony fills.

----------------------------------------------------------------------
RUNNING IT
----------------------------------------------------------------------
Windows:  unzip the whole folder, then run Undermound.exe.
          Windows may warn that the app is from an unknown publisher (the beta is not
          signed yet): choose "More info", then "Run anyway".
Linux:    unzip, then run ./Undermound.x86_64   (needs Vulkan graphics drivers).

Keep the files together: the .exe / .x86_64, Undermound.pck and the data_ folder.
Nothing to install: .NET is included.

New to the game? Choose "Tutorial: the first spring" on the title screen.

----------------------------------------------------------------------
CONTROLS
----------------------------------------------------------------------
Left drag ............ use the tool (Shift + drag erases)
1-7 .................. Dig, Nursery, Store, Trail, Avoid, Cancel, Look
[ ] .................. brush size
Right drag, WASD ..... move the camera          Mouse wheel ... zoom
Look + click an ant .. see what it is doing     F ... follow it     Q ... the queen
Space, + , - ......... pause and speed (1x, 2x, 4x)
R .................... rain now                 T ... show scent trails
F5 / F9 .............. quick save / quick load
Esc .................. menu (save, settings, controls, lineage, quit)

Trail, Avoid and Cancel work on the surface (above the ground line); the other tools
work on the soil.

----------------------------------------------------------------------
SAVES AND SETTINGS
----------------------------------------------------------------------
The game autosaves every season and when you quit. "Continue" on the title screen picks
up where you left off. Your lineage (every colony and daughter) is kept separately.

Windows: %APPDATA%\Godot\app_userdata\Undermound\
Linux:   ~/.local/share/godot/app_userdata/Undermound/

Delete colony.sav to start over; delete lineage.json to clear the family tree.

----------------------------------------------------------------------
THIS IS A BETA
----------------------------------------------------------------------
Known gaps: one save slot; one species (the black garden ant) and one garden; music and
sound are made by the game itself (recorded sound comes later); no controller support yet;
not tested on every graphics card. A year is 72 minutes at 1x speed.

Please tell us what confused you, what you loved, where you got stuck, and how far your
lineage went. Screenshots of your nests are very welcome.
