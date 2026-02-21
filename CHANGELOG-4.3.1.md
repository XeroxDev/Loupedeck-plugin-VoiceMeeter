# Changelog for v4.3.1

## Features

* **Improved Action Grouping**: Actions now grouped by Hardware Input #N / Virtual Input #N / Bus A-H to match VoiceMeeter UI layout
  - User-defined labels shown as action names
  - Hierarchical grouping (group > action name)
  - Consistent grouping regardless of user naming

## Refactoring

* **Resource Disposal**: Implemented IDisposable pattern for proper cleanup
  - Added Dispose() to BooleanBaseCommand, SingleBaseAdjustment, and RawAdjustment
  - Prevents memory leaks from undisposed Subjects
  - Proper resource cleanup on plugin unload

* **Removed IsRealClass Dead Code**: Eliminated unnecessary complexity
  - Removed isRealClass parameter from all base classes
  - Replaced with IsEnabled flag for version-specific features
  - Simplified all 27 concrete implementations
  - Fixed OnUnload bug (was calling base.OnLoad)

## Bug Fixes

* **Link File Path**: Fixed duplicate path issue in .link file
  - Use OutDir directly instead of calculating absolute path
  - Ensures plugin loads correctly in Loupedeck service

## Documentation

* Updated RECOMMENDATIONS.md with completed refactoring status (64% complete)
