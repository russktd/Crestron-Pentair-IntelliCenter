================================================================================

Pentair IntelliCenter Circuit Engine v1 (SIMPL# / 3-Series \& 4-Series)

================================================================================



OVERVIEW

\--------

Companion module to the main Pentair IntelliCenter Engine. Provides dedicated

on/off, dimmer level, and color-changing light show/mode control (IntelliBrite,

SAM, GloBrite, etc.) for a single physical circuit without opening an additional

TCP connection.



Drop one instance per controlled light or dimmer circuit and link it to the

main engine via MainModuleId. If the main engine has not finished initializing

at startup, this module automatically retries attachment every 1 second and

binds as soon as topology discovery completes.



================================================================================

PARAMETERS

================================================================================

MainModuleId

&#x20;   Matches the registered ID of the main Pentair IntelliCenter Engine module.

&#x20;   Default: 1d (the main engine auto-registers as ID 1 on startup).



CircuitNumber

&#x20;   1-based physical circuit index matching the corresponding slot on the main

&#x20;   engine's circuitName$\[1..60] output (e.g., 4d for Pool Light, 5d for Spa

&#x20;   Light). Default: 1d.



================================================================================

ANALOG INPUTS

================================================================================

circuitStatusSet

&#x20;   Controls circuit power state (writes CIRCUIT.STATUS):

&#x20;     0d - OFF

&#x20;     1d - ON



setDimmer

&#x20;   Sets dimmer output percentage on dimmable light circuits (writes

&#x20;   CIRCUIT.ACT):

&#x20;     1d - 30%

&#x20;     2d - 40%

&#x20;     3d - 50%

&#x20;     4d - 60%

&#x20;     5d - 70%

&#x20;     6d - 75%

&#x20;     7d - 80%

&#x20;     8d - 90%

&#x20;     9d - 100%



setUse

&#x20;   Sends color-light show, sync, or fixed-color commands (writes CIRCUIT.USE):

&#x20;     -- Sync / Control Commands --

&#x20;      1d - ROTATE  (Color Rotate)

&#x20;      2d - STOP    (Rotate Stop)

&#x20;      3d - SYNC    (Color Sync)

&#x20;      4d - SWIM    (Color Swim)

&#x20;      5d - HOLD    (Hold)

&#x20;      6d - RECALL  (Recall)

&#x20;      7d - MODE    (Mode)

&#x20;      8d - RESET   (Reset)

&#x20;      9d - THUMP   (Thump)

&#x20;     10d - (Unused)



&#x20;     -- Color Shows --

&#x20;     11d - COLORS  (SAM Color Mode)

&#x20;     12d - PARTY   (Party)

&#x20;     13d - ROMAN   (Romance)

&#x20;     14d - CARIB   (Caribbean)

&#x20;     15d - AMERCA  (American)

&#x20;     16d - SSET    (Sunset)

&#x20;     17d - ROYAL   (Royalty)



&#x20;     -- SAM Fixed Colors --

&#x20;     18d - BLUE    (SAM Blue)

&#x20;     19d - GREEN   (SAM Green)

&#x20;     20d - LTGRN   (SAM Light Green)

&#x20;     21d - RED     (SAM Red)

&#x20;     22d - LTRED   (SAM Light Red)

&#x20;     23d - MAGNTA  (SAM Magenta)

&#x20;     24d - AQUA    (SAM Aqua)

&#x20;     25d - WHITE   (SAM White)



&#x20;     -- IntelliBrite Fixed Colors --

&#x20;     26d - BLUER   (IntelliBrite Blue)

&#x20;     27d - GREENR  (IntelliBrite Green)

&#x20;     28d - REDR    (IntelliBrite Red)

&#x20;     29d - WHITER  (IntelliBrite White)

&#x20;     30d - MAGNTAR (IntelliBrite Magenta)



&#x20;   Note: Hold DebugEnable high on the main engine module and change colors

&#x20;   from the Pentair panel or app to verify the exact C000x.USE string in

&#x20;   Text Console if a fixture uses a firmware-specific code.



================================================================================

ANALOG OUTPUTS

================================================================================

circuitStatusFb

&#x20;   Live circuit power feedback:

&#x20;     0d - OFF

&#x20;     1d - ON



dimmerStateFb

&#x20;   Live dimmer preset feedback (1d-9d matching the setDimmer table above).

&#x20;   Clears to 0d on disconnect or config reset.



circuitUse

&#x20;   Live active color/show mode feedback (1d-30d matching the setUse table

&#x20;   above). Clears to 0d on disconnect or config reset.



================================================================================

SERIAL OUTPUTS

================================================================================

circuitSubtype

&#x20;   Reported IntelliCenter circuit subtype string (CIRCUIT.SUBTYP), such as

&#x20;   INTELLI, SAM, DIMMER, LIGHT, or GENERIC. Useful for driving touch panel

&#x20;   subpage visibility based on fixture capability.



CIRCUIT SUBTYPE OUTPUTS (DIGITAL)

\---------------------------------

Mutually exclusive flags decoded from Pentair SUBTYP. All outputs clear to 0

on disconnect, refresh, or when the circuit index is unassigned.



typeGenericFb       - High when SUBTYP is GENERIC or LEGACY (standard relay).

typeStandardLightFb - High when SUBTYP is LIGHT (standard on/off pool light).

typeMagicStreamFb   - High when SUBTYP is MAGIC2, MAGIC, or MAGSTRM

&#x20;                     (MagicStream laminar).

typeIntelliBriteFb  - High when SUBTYP is INTELLI (IntelliBrite color LED).

typeColorCascadeFb  - High when SUBTYP is CASCADE, COLOR, or CCASCADE

&#x20;                     (ColorCascade LED bubbler).

typeDimmerFb        - High when SUBTYP is DIMMER or DIM (dimmable light).

typeGloBriteColorFb - High when SUBTYP is GLOW (GloBrite color LED).

typeGloBriteWhiteFb - High when SUBTYP is GLOWW (GloBrite white LED).

typeSpillwayFb      - High when SUBTYP is SPILLWAY or SPILL (spillway mode).



NOTES

\-----

\- If a panel reports an unmapped SUBTYP (such as CLEANER, SAM, or SAL), the

&#x20; raw value still appears on circuitSubtype$ while all subtype flags stay 0.



