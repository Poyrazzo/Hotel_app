##TGA Reporter for Hotels

Standalone Windows desktop application for preparing monthly TGA accommodation reporting data from because turkish government wanted new ınfo about stay at hotel customers

## Current Status

- Phase 1 completed: requirements and data rules are documented in `Docs/Phase1_Requirements_Data_Rules.md`.
- Phase 2 completed: .NET solution skeleton, WPF app, core library, test project, ClosedXML dependency, publish profile, and project hygiene files are in place.
- Phase 3 completed: domain models, calculation engine, validation rules, financial calculation, and edge-case tests are in place.
- Phase 4 completed: Excel import pipeline, file selection, column detection, row normalization, skip logic, diagnostics, and importer tests are in place.
- Phase 5 completed: TCMB EUR/TRY lookup, XML parsing, fallback behavior, manual rate path, session cache, and tests are in place.
- Phase 6 completed: Turkish WPF workflow screen, progress/status states, validation UI, result preview, async processing flow, activity log, dark/light mode, and adjustable font size are in place.
- Phase 7 completed: formatted TGA Excel export (summary + matrix + warnings sheets, totals row, save dialog with overwrite protection) and read-back tests.
- Phase 8 completed: 10k-row performance test, robust error handling (locked files, TCMB timeout/fallback, zero-division), file-based support logging without guest-level data, and a global exception handler.
- Phase 9 completed: self-contained single-file `win-x64` publish, no .NET/Office prerequisites, Turkish user guide (`Docs/Kullanim_Kilavuzu.md`), and release checklist (`Docs/Release_Checklist.md`).
- Phase 10 completed: hand-calculated end-to-end acceptance test, Jan 2025-Apr 2026 backfill sweep, workflow fixes, and v1.0 freeze. Release notes in `RELEASE_NOTES.md`.
