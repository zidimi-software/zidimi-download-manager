# Note must read

## Build & cleanup

- Only run `dotnet build` (Debug). Never run a Release build.
- After any command or build, delete temporary files: names like `trash`, `.tmp`, `.ps1`, `.py`, or files without an extension.

## Files & documentation

- `README.md` lives only in the solution root.
- Documentation goes in `docs`.
  - Task write-ups: `docs/tasks/<timeline>/<task description>/` with a checklist.
  - Feature docs: `docs/features/<feature description>/`.
- Do not access files or folders outside this solution, except the Zidimi SDK (read-only).
- Read `must_code.md` file.
- You can read all .md file in `docs\support_design` to support design (.xaml) effectively. 
- You can capture screen from app and template to support design effectively.  
- You can read/ access all files in .source folder to support design effectively.
- Each session chat, you should save memory via save file at locate directory .memory\<date time>\<random name>.md


## Themes

- `Themes/Icons.xaml`: app-only icons and paths (keys). If template icon not match or not like as Zidimi SDK icons, you can  add new icons to Icons.xaml in Project UI/GUI and use it.
- `Themes/Light.xaml`: and `Themes/Dark.xaml`: colours.
- Theme options: Dark, Light, Auto (when possible).
- In the this project several dialogs/alerts are grouped or shared; analyse them carefully before changing one.
- `Themes/DesignTokens.xaml`: contains datatype, style (key and value style) and varibles. Example:   <Thickness x:Key="Design.Margin.SectionBottom">0,0,0,28</Thickness>
- Should use your eye and your script to support design UI effectively.

## Language & replies

- English is always the primary UI language; write it first.
- Other languages come later, only when requested.
- Always reply in Vietnamese. Keep the Vietnam layout responsive.

## Zidimi SDK [D:\Data\Tailieu\Projects\CSharp\zidimi-sdk]

- Read-only. Never change or copy it wholesale; inspect only what is needed.

## Architecture

- Clean architecture: Core (kernel) → Services → UI.

## Code quality

- Zero warnings: fix nullable warnings (CS8600, CS8601, CS8602, CS8603, CS8604, CS8618, CS8625).
- Zero vulnerability warnings: keep NuGet packages on current secure versions.
- Use `required` or nullable annotations for non-nullable fields/properties.
- Replace obsolete APIs (for example SYSLIB0012).
- Add XML documentation for public APIs (CS1591).
- Clean code: consistent naming, proper null handling, no dead code, clean files and layering.
- Comment: if you write comment, you should comment via English.

## Git/ GitHub
- Let's write git message commit via english language and convention
- Git commit must using contribute user (me) only: author and committer are the repo owner.
- Never add another user or co-author (no Co-Authored-By, no AI attribution footer).