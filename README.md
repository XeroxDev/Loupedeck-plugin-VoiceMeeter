# 1. Table of content

- [1. Table of content](#1-table-of-content)
- [2. Badges](#2-badges)
- [3. What is this Plugin?](#3-what-is-this-plugin)
- [4. Support / Feedback](#4-support--feedback)
- [5. How to use it?](#5-how-to-use-it)
  - [5.1 Finding channel actions](#51-finding-channel-actions)
  - [5.2 Raw Command scripts](#52-raw-command-scripts)
- [6. How to contribute?](#6-how-to-contribute)

## 2. Badges

[![Forks](https://img.shields.io/github/forks/XeroxDev/Loupedeck-plugin-VoiceMeeter?color=blue&style=for-the-badge)](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/network/members)
[![Stars](https://img.shields.io/github/stars/XeroxDev/Loupedeck-plugin-VoiceMeeter?color=yellow&style=for-the-badge)](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/stargazers)
[![Watchers](https://img.shields.io/github/watchers/XeroxDev/Loupedeck-plugin-VoiceMeeter?color=lightgray&style=for-the-badge)](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/watchers)
[![Contributors](https://img.shields.io/github/contributors/XeroxDev/Loupedeck-plugin-VoiceMeeter?color=green&style=for-the-badge)](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/graphs/contributors)

[![Issues](https://img.shields.io/github/issues/XeroxDev/Loupedeck-plugin-VoiceMeeter?color=yellow&style=for-the-badge)](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/issues)
[![Issues closed](https://img.shields.io/github/issues-closed/XeroxDev/Loupedeck-plugin-VoiceMeeter?color=yellow&style=for-the-badge)](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/issues?q=is%3Aissue+is%3Aclosed)

[![Issues-pr](https://img.shields.io/github/issues-pr/XeroxDev/Loupedeck-plugin-VoiceMeeter?color=yellow&style=for-the-badge)](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/pulls)
[![Issues-pr closed](https://img.shields.io/github/issues-pr-closed/XeroxDev/Loupedeck-plugin-VoiceMeeter?color=yellow&style=for-the-badge)](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/pulls?q=is%3Apr+is%3Aclosed)
[![PRs welcome](https://img.shields.io/badge/PRs-welcome-brightgreen.svg?style=for-the-badge)](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/compare)

<!-- [![Build](https://img.shields.io/github/workflow/status/XeroxDev/Loupedeck-plugin-VoiceMeeter/CI-CD?style=for-the-badge)](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/actions?query=workflow%3A%22CI-CD%22) -->
[![Release](https://img.shields.io/github/release/XeroxDev/Loupedeck-plugin-VoiceMeeter?color=black&style=for-the-badge)](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/releases)
[![Downloads](https://img.shields.io/github/downloads/XeroxDev/Loupedeck-plugin-VoiceMeeter/total.svg?color=cyan&style=for-the-badge&logo=github)](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/releases)

[![Awesome Badges](https://img.shields.io/badge/badges-awesome-green?style=for-the-badge)](https://shields.io)

## 3. What is this Plugin?

This Loupedeck Plugin allows you to control the [VoiceMeeter](https://voicemeeter.com) application

## 4. Support / Feedback

You found a bug? You have a feature request? I would love to hear about it in the [issue tracker](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/issues/new/choose) or click on the "Issues" tab here on the GitHub repositorie!

You can also join [my Discord server](https://x.xeroxdev.de/s/discord)

## 5. How to use it?

1. Install the [VoiceMeeter](https://voicemeeter.com) App
2. Install the Plugin
3. Add Actions to Loupedeck
4. Have fun controlling your voicemeeter

If Voicemeeter isn't running, or the plugin can't reach it for more than a few seconds, the buttons show a dashed "VM offline" image until it's back.

### 5.1 Finding channel actions

Per-channel actions (mute, gain, routing, …) are grouped in the action list by channel, using the names shown in VoiceMeeter:

| Channel | Group name |
|---|---|
| Physical inputs | `Physical In · In 1`, `Physical In · In 2`, … |
| Virtual inputs | `Virtual In · VAIO`, `Virtual In · AUX`, `Virtual In · VAIO3` |
| Physical outputs (master section) | `Physical Out · A1`, `Physical Out · A2`, … |
| Virtual outputs (master section) | `Virtual Out · B1`, `Virtual Out · B2`, … |

If you have named a channel in VoiceMeeter, the name is added to the end, e.g. `Physical In · In 1 · Mic`. The button shows the short form, e.g. `A1` or `In 1 · Mic`.

Renamed a channel while the plugin is running? The button updates straight away; the action list picks up the new name after the plugin restarts.

### 5.2 Raw Command scripts

The **Raw Command** action can toggle any VoiceMeeter parameter or run several commands with one button press. Add it to your device and fill in:

| Field | Description |
|---|---|
| Display Name | Text shown on the button |
| API | A parameter name, or a script (see below) |
| On Color / Off Color | Optional button colours in hex, e.g. `#FF0000` |

Parameter names follow the [VoiceMeeter Remote API](https://voicemeeter.com/developer.htm), e.g. `Strip[0].Mute`, `Bus[1].Mono`, `Strip[2].A1`. Strips and buses are numbered from 0. For the full list of parameters, see [VOICEMEETER_REMOTE_API.md](VOICEMEETER_REMOTE_API.md#parameters).

#### Single parameter

Enter just the parameter name:

```
Strip[0].Mute
```

Each press switches the parameter between 0 and 1. If the parameter can't be read back (for example `Command.Restart`), each press sets it to 1 instead.

#### Scripts

Anything containing `=` or `;` is run as a script. Separate commands with `;`, `,` or new lines:

```
Strip[0].Mute = 1; Strip[1].Mute = 1; Bus[0].Mute = 0
```

Use `%toggle%` to flip a parameter's current value:

```
Strip[0].A1 = %toggle%; Strip[0].B1 = %toggle%
```

You can mix toggles and fixed values:

```
Strip[0].Mute = %toggle%
Bus[0].Mono = 1
Strip[3].Gain = -10
```

#### Button state

For a single parameter, the button shows **On** when the parameter is 1 and **Off** otherwise.

A script button shows **On** while Voicemeeter matches the script:

- Every assignment whose parameter can be read back must currently hold the assigned value.
- `%toggle%` counts as "is 1".
- Assignments that can't be read back (e.g. `Command.Preset[0].Recall = 1`) or that assign text are ignored.
- If nothing is left to check, the button has no state and works as a plain trigger.

#### Things to know

- `%toggle%` only works on parameters that can be read and are 0 or 1 (mute, solo, A1–A5, B1–B3, mono and so on). If any `%toggle%` in a script can't be read, none of the script runs.
- Every `%toggle%` uses the value from before the script starts. Toggling the same parameter twice in one script sets it to the same value twice; it doesn't switch back.
- Commas inside quoted text don't split commands, so `Strip[0].Label = "Mic, USB"` works.

### 5.3 Known limitations

- **Smaller images on named actions.** Actions you create from a template with a **Display Name** (Raw Command, Level Display, ...) get a layout from Loupedeck with the image above the name, so the image is drawn smaller than on the built-in actions. The plugin can't change that layout. Leaving the name empty makes the image fill the button, but then the action has no name in the list.
- **Custom icons stop live updates.** Saving an action in Loupedeck's icon editor replaces the live image (state, meter, ...) with a static picture.
- **Voicemeeter client slots.** Voicemeeter accepts a limited number of remote clients (the "R" indicators). Apps that crash or get killed keep their slot until Voicemeeter restarts. If Voicemeeter drops the plugin's session, the plugin notices and logs in again on its own.

## 6. How to contribute?

Just fork the repository and create PR's. See [CONTRIBUTING.md](CONTRIBUTING.md) for setup and conventions.

> [!NOTE]
> We're using [release-please](https://github.com/googleapis/release-please) to optimal release the library.
> release-please is following the [conventionalcommits](https://www.conventionalcommits.org) specification.
