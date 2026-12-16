\# Build Instructions (SIMPL# Library `.clz`)



This project targets \*\*Crestron 3-Series and 4-Series\*\* control processors. Building the `.clz` archive from the C# source files requires \*\*Visual Studio 2008 SP1\*\* with the \*\*Crestron SIMPL# Plug-In\*\* installed so the assembly compiles against \*\*.NET Compact Framework 3.5\*\* (C# 3.0) and passes the Crestron SIMPL# sandbox verification.



> \*\*Note:\*\* A `.clz` compiled in Visual Studio 2008 (.NET CF 3.5) runs natively on both 3-Series and 4-Series processors.



\---



\## Prerequisites



1\. \*\*Visual Studio 2008 Professional (with SP1)\*\*

2\. \*\*.NET Compact Framework 3.5 Power Toys / Redistributable\*\* (installed with VS2008 Smart Device support)

3\. \*\*Crestron SIMPL# Plug-In for Visual Studio 2008\*\* (available via Crestron Software / SDK downloads)

4\. \*\*Crestron SIMPL Windows \& SIMPL+ Cross Compiler\*\* (for compiling the `.usp` wrappers)



\---



\## 1. Open or Create the SIMPL# Project



\### Option A: Open the Included Solution (`.sln`)

1\. Open `src/<ProjectName>.sln` in \*\*Visual Studio 2008\*\*.

2\. In \*\*Solution Explorer\*\*, verify the project references resolve cleanly (especially `SimplSharpCustomAttributesInterface`, `SimplSharpHelperInterface`, `SimplSharpNewtonsoft`, and `mscorlib` / `System` from the .NET Compact Framework 3.5 SDK).



\### Option B: Create a Fresh SIMPL# Library Project

If recreating the project file manually:

1\. In Visual Studio 2008, select \*\*File $\\rightarrow$ New $\\rightarrow$ Project\*\*.

2\. Under \*\*Visual C# $\\rightarrow$ Smart Device $\\rightarrow$ Crestron\*\*, select \*\*SIMPL# Library\*\*.

3\. Name the project to match the `#USER\_SIMPLSHARP\_LIBRARY` directive in the `.usp` files.

4\. Remove the default `Class1.cs` and add all `.cs` files from `src/` (\*\*Project $\\rightarrow$ Add Existing Item\*\*).

5\. Ensure the project references \*\*`SimplSharpNewtonsoft`\*\* (required for JSON parsing/serialization on port `6681`).



\---



\## 2. Build the `.clz` Archive



1\. Set the active solution configuration to \*\*Release\*\* (or \*\*Debug\*\*).

2\. Click \*\*Build $\\rightarrow$ Build Solution\*\* (`Ctrl+Shift+B`).

3\. Verify the \*\*Output\*\* window reports `0 errors` and that the Crestron post-build sandbox check succeeds.

4\. Locate the generated `.clz` file in:

&#x20;  ```text

&#x20;  src/bin/Release/<LibraryName>.clz

