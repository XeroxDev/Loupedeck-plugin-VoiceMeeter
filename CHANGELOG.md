# Changelog

All notable changes to this project will be documented in this file. See [standard-version](https://github.com/conventional-changelog/standard-version) for commit guidelines.

## [5.1.0](https://github.com/furtiveloki/Loupedeck-plugin-VoiceMeeter/compare/v4.3.1...v5.1.0) (2026-12-13)

### Features

* detect the running edition and tighten parameter polling ([027ff7e](https://github.com/furtiveloki/Loupedeck-plugin-VoiceMeeter/commit/027ff7e2e87c444f83deada7905266aaff1d1832))
* **levels:** add a Name Color option to Level Display ([95486fd](https://github.com/furtiveloki/Loupedeck-plugin-VoiceMeeter/commit/95486fdd54a30cd32112422dccda81681d3bf1b0))
* **levels:** log level polling stalls, slow refreshes and failed reads ([a56ff17](https://github.com/furtiveloki/Loupedeck-plugin-VoiceMeeter/commit/a56ff17d2315f934b66ba6daa8e1d1a03b44eac0))
* name channels after Voicemeeter's own channel names ([40ab30a](https://github.com/furtiveloki/Loupedeck-plugin-VoiceMeeter/commit/40ab30a1a9806901d286a977bf451ddadb7be05e))
* **raw-command:** show script buttons as on while Voicemeeter matches the script ([0994458](https://github.com/furtiveloki/Loupedeck-plugin-VoiceMeeter/commit/0994458446f021013c23ac7478e74f8188376fd0))
* replace left/right level meters with one stereo meter ([e5495c6](https://github.com/furtiveloki/Loupedeck-plugin-VoiceMeeter/commit/e5495c67fff2d017fe4e2f95b3ac244080ec90e3))
* show a "VM offline" placeholder once Voicemeeter is unreachable ([cc488a4](https://github.com/furtiveloki/Loupedeck-plugin-VoiceMeeter/commit/cc488a448700d7c2653b7f7309d0e4d6837f1cc8))

### Bug Fixes

* **actions:** keep every Raw Command and Raw Adjustment button updating ([4588230](https://github.com/furtiveloki/Loupedeck-plugin-VoiceMeeter/commit/4588230697b08abb423d381326b3c9bb6c34a5a7))
* **actions:** subscribe built-in actions created after load, and register them on first use ([4501b29](https://github.com/furtiveloki/Loupedeck-plugin-VoiceMeeter/commit/4501b29380986e1f0fc8cf1f091e25b416852138))
* **adjustment:** stop the dial from jumping when the scale factor isn't 1 ([4e95c2e](https://github.com/furtiveloki/Loupedeck-plugin-VoiceMeeter/commit/4e95c2e33a333768218b613dd74c95a02b911f59))
* **api:** log out of Voicemeeter when the plugin service exits ([191139b](https://github.com/furtiveloki/Loupedeck-plugin-VoiceMeeter/commit/191139b9e271288a7c60b60fc1a6c1feb89776db))
* **api:** serialize Remote API calls and refuse them while logged out ([272302e](https://github.com/furtiveloki/Loupedeck-plugin-VoiceMeeter/commit/272302e3153b59127d8027b58bb9742e7fb25409))
* back off reconnects and keep session on non-fatal refresh errors ([5c995a3](https://github.com/furtiveloki/Loupedeck-plugin-VoiceMeeter/commit/5c995a34b6998f960af6f1d8e7d95f6f27187d16))
* **build:** stop shipping PluginApi.dll and SkiaSharp.dll in the package ([ac5b531](https://github.com/furtiveloki/Loupedeck-plugin-VoiceMeeter/commit/ac5b5315852e8150d7be6ebc49d207a218933c3f))
* **config:** give Voicemeeter Basic one A bus, not two ([ca37d6f](https://github.com/furtiveloki/Loupedeck-plugin-VoiceMeeter/commit/ca37d6fdd909abbf919b990a9ebbc60cc5700251))
* **levels:** keep every Level Display meter updating ([ddcef58](https://github.com/furtiveloki/Loupedeck-plugin-VoiceMeeter/commit/ddcef583372a45c30697d63a9a41ad9ddc4b7114))
* make Level Display meters update and use correct channels ([6cee4b6](https://github.com/furtiveloki/Loupedeck-plugin-VoiceMeeter/commit/6cee4b62406b7a9d154bef50c79f57630bcb57ce))
* **raw-adjustment:** draw the image at the button's size ([70612db](https://github.com/furtiveloki/Loupedeck-plugin-VoiceMeeter/commit/70612dbdf3e28d8b1ea184973e2a5a90e0e236aa))
* **state:** log in again when Voicemeeter silently drops the session ([d670f67](https://github.com/furtiveloki/Loupedeck-plugin-VoiceMeeter/commit/d670f67e15ada76251a297ddacbc8c1e0bab491b))
* **state:** reconnect when a parameter or level poller faults ([017e941](https://github.com/furtiveloki/Loupedeck-plugin-VoiceMeeter/commit/017e9419c4f21f587f7232a4659a0b40f415e4be))
* stop login/logout thrash when Voicemeeter is not running ([d2ae411](https://github.com/furtiveloki/Loupedeck-plugin-VoiceMeeter/commit/d2ae411a76ee9b0a7fe02c481cbfc03fdfd86e57))

### Performance Improvements

* **actions:** coalesce Raw Command and Raw Adjustment redraws ([7b5f007](https://github.com/furtiveloki/Loupedeck-plugin-VoiceMeeter/commit/7b5f00767b8badfb78f01e3679c76048b50bd6ec))
* **actions:** release Raw targets no button has drawn for 30 seconds ([60262d0](https://github.com/furtiveloki/Loupedeck-plugin-VoiceMeeter/commit/60262d04fd14e0546e27b41d550b021f765fca3f))

## [4.2.0](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/compare/v4.1.0...v4.2.0) (2026-07-05)

### Features

* **raw-command:** support raw scripts, toggles, and multi-actions ([59f09f1](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/59f09f1885d3cad0a399629aa06fbc244538ac16))

### Bug Fixes

* auto-reconnect broke, re-implemented it with improved detection system ([ea665bb](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/ea665bb0288490df95861c0d86747aa0f6a8934e))
* broken discord link ([46a79e2](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/46a79e2ebc49677e682ef0f075971dabdeeafcd5))
* copy-paste unload bugs in base action classes ([e07a364](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/e07a364e4546bbeaef0c109d2653ab700b1fa922))
* exception on shutdown ([9e1f878](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/9e1f87818bdc41a2fb8337581e2eaee5778e2c78))
* harden unregister on plugin onload ([819b743](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/819b743b8c9bcd7771d91a7e1998556ce27505be))
* improve action image rendering ([027cf52](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/027cf52832085491384ac7a046633fdf41b44897))
* latest version crashes ([9e1f878](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/9e1f87818bdc41a2fb8337581e2eaee5778e2c78))
* make raw command probing silent for write-only VM commands ([2e30339](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/2e3033943546ee4eaf3977e64e8d01101b8d1a81))
* prevent invalid action ids from falling through into array access ([61beb97](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/61beb9729da0edd60cb5580e05eebb2b5f0a0ff5))
* remove unsupported RawAdjustment textbox format and align validation with parsing ([bf4579b](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/bf4579bdbf08ef38551891c8cf80be683db1b7b5))
* save configuration routing ([a2b8ade](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/a2b8ade71f8213a3074fd9b8db35aff305871e5a))
* support multi-command scripts with comma, semicolon, and newline separators ([4abefb1](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/4abefb1c5f54912d4dff23081e41f6f6da920af5))
* tighten raw action validation and lifecycle ([7709e0c](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/7709e0cb9e37a4cd4588b6d2641637fd4fcf475f))

### Performance Improvements

* update render frequency to increase performance ([41e8747](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/41e87475c486d43ee429b1218e8f535d2116f2c4))

## [4.1.0](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/compare/v4.0.1...v4.1.0) (2025-03-25)

### Features

* add level meters display ([dd016ef](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/dd016ef4a85bab7c459b566ec7abdac6b90f12ba))

### Bug Fixes

* actions don't get loaded due to api changes ([a9de069](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/a9de0693930b7d4339fa518e7f2623b427f53efe))

### Performance Improvements

* optimize performance for image drawing and levels update ([0dbcfcb](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/0dbcfcbe803f3b28421c4c549130eed656f5c708))

## [4.0.1](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/compare/v4.0.0...v4.0.1) (2024-10-03)

### Bug Fixes

* raw command doesn't update from outside sources ([72cb55f](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/72cb55fa810c037d6c1ad2af794e6a4e15665c9a))

## [4.0.0](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/compare/v3.0.0...v4.0.0) (2024-09-28)

### ⚠ BREAKING CHANGES

* migration to v6 ([#24](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/issues/24))

### Features

* add raw commands and adjustments ([#27](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/issues/27)) ([676b152](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/676b1525b5835a775441cab64e3a161dc6a07087))
* migration to v6 ([#24](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/issues/24)) ([56b05fd](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/56b05fd36c396e538b7b496fc84528b8e04dd60a))

## v3.0.0 (2023-02-26)

### BREAKING CHANGE

* Due to the structure change, all actions have to be added again. We're sorry for
the inconvenience!

### Feat

* add multi-state possibility
* remoddeled volume bar
* add command name to the bottom of adjustment bars
* add bus sel command
* named adjustment commands with mute indicator
* Load command support (#13)
* Pan_x, Pan_y adjustment support (#11)

### Fix

* volume bar just shows 'Gain'
* strips/buses recognition breaks due to faulty characters
* Fix a bug that could cause InvalidOperationException in foreach statements. (#14)
* give every icon the right number (#10)

### Refactor

* replace fontSize with cmdSize
* update plugin to latest structure
* change volume bar text to be at the top
* replace .Drawings with SkiaSharp

## v2.0.1 (2022-05-16)

### Fix

* give every icon the right color
* icons update again

## [2.0.0](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/compare/v1.0.0...v2.0.0) (2022-04-04)

### ⚠ BREAKING CHANGES

* This code will only run in Loupedeck 5 due to api changes

### Features

* Loupedeck 5 Beta support ([72811bd](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/72811bd594e6d49bcf7c80f73013ee5b24bc7031))
* min / max value limiting for encoders ([#8](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/issues/8)) ([c8df8d8](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/c8df8d8d56dc11053ad03e8170c53b947ce7ade0))
* only trigger updates for the specific values that change ([#6](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/issues/6)) ([36d2476](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/36d2476dfcfa316b7afcd5ecb1d9c65b6311da40))
* the icons are reflecting now the color scheme from VoiceMeeter ([8246d01](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/8246d01050efcc10699bf25b75a56f7340462631))

### Bug Fixes

* better detection of voicemeeter version if setup exe was differently named ([#9](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/issues/9)) ([cec3232](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/cec3232754a93103b258ff83a652d2c0373e5522))
* volume sliders should look normal again ([b9ae829](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/commit/b9ae829d4cfeb33070dba785f8838226a1ee1b70))

## 1.0.0 (2021-12-08)
