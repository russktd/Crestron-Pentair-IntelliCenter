# Pentair IntelliCenter IP Control for Crestron (3-Series & 4-Series)

Two-way TCP/IP control and real-time feedback module for Pentair IntelliCenter pool and spa automation systems over local TCP (default port `6681`) using newline-delimited JSON. No cloud account or local authentication is required.

## Features
- **Auto-Discovery & Paced Feedback:** Automatically discovers bodies, heaters (including ETi Hybrid modes), physical circuits, feature circuits, circuit/light groups, pumps, air temperature, IntelliChlor, and IntelliChem, subscribing to `NotifyList` updates in paced batches.
- **Multi-System Support:** Link multiple IntelliCenter controllers in a single program using unique `ModuleID` assignments across Core Client and child Circuit/Pump modules.
- **Color & Show Lighting:** Child Circuit modules control GloBrite, IntelliBrite, and SAM color/show modes via `ACT` commands while tracking active state from `USE` feedback.
- **Connection Resilience:** Serialized single-in-flight command queue, 30-second keepalive, automatic socket reconnection, and a `ucmd$` raw JSON diagnostic input.

## Installation
1. Download the latest release package from the [**Releases**](../../releases) tab (or the `simpl/` directory).
2. Copy the `.clz`, `.usp`, and `.umc` files into your project directory (or Crestron `Usrsplus` / `Usrmacro` folders).
3. Add the Core Client module to your SIMPL Windows program, configure `IPAddressOrHostname` and `ModuleID`, and link child Circuit/Pump modules using the matching `ModuleID`.
4. See the module F1 help (`#HELP_BEGIN`) or `docs/` for full parameter, input, and output signal documentation.

## Disclaimer
This module has **not been fully tested with IntelliChem** or every possible auxiliary/pump hardware configuration. It is provided as-is without warranty—please test thoroughly on your target system and **use at your own risk**.

## Acknowledgments
Protocol logic and reference architecture adapted from [joyfulhouse/pyintellicenter](https://github.com/joyfulhouse/pyintellicenter), licensed under the MIT License.



