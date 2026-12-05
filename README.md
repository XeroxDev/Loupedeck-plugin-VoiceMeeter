# 1. Table of content
- [1. Table of content](#1-table-of-content)
- [2. Badges](#2-badges)
- [3. What is this Plugin?](#3-what-is-this-plugin)
- [4. Support / Feedback](#4-support--feedback)
- [5. How to use it?](#5-how-to-use-it)
- [6. How to contribute?](#6-how-to-contribute)

# 2. Badges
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
[![Downloads](https://img.shields.io/github/downloads/XeroxDev/Loupedeck-plugin-VoiceMeeter/total.svg?color=cyan&style=for-the-badge&logo=github)]()

[![Awesome Badges](https://img.shields.io/badge/badges-awesome-green?style=for-the-badge)](https://shields.io)

# 3. What is this Plugin?
This Loupedeck Plugin allows you to control the [VoiceMeeter](https://voicemeeter.com) application

# 4. Support / Feedback
You found a bug? You have a feature request? I would love to hear about it [here](https://github.com/XeroxDev/Loupedeck-plugin-VoiceMeeter/issues/new/choose) or click on the "Issues" tab here on the GitHub repositorie!

You can also join my discord [here](https://x.xeroxdev.de/s/discord)

# 5. How to use it?

1. Install the [VoiceMeeter](https://voicemeeter.com) App
2. Install the Plugin
3. Add Actions to Loupedeck
4. Have fun controlling your voicemeeter

## Raw Command

The **API** field takes either a single parameter or a small Voicemeeter script:

- `Strip[0].Mute` toggles that parameter between 0 and 1.
- `Strip[0].A1 = 1; Strip[0].A2 = 0` runs the script. Separate commands with `;`, `,` or line breaks. Commas inside
  quoted text (`Strip[0].Label = "Mic, Desk"`) don't split.
- `%toggle%` sets a parameter to the opposite of its current value, e.g. `Strip[0].Mute = %toggle%; Strip[0].Solo = 0`.

A script button is **on** while Voicemeeter matches the script:

- Every assignment whose parameter can be read back must currently hold the assigned value.
- `%toggle%` counts as "is 1".
- Assignments that can't be read back (e.g. `Command.Preset[0].Recall = 1`) or that assign text are ignored.
- If nothing is left to check, the button has no state and works as a plain trigger.

## Known limitations

- **Smaller images on named actions.** Actions you create from a template with a **Display Name** (Raw Command,
  Levels, ...) get a layout from Loupedeck with the image above the name, so the image is drawn smaller than on the
  built-in actions. The plugin can't change that layout. Leaving the name empty makes the image fill the button, but
  then the action has no name in the list.
- **Custom icons stop live updates.** Saving an action in Loupedeck's icon editor replaces the live image (state,
  meter, ...) with a static picture.
- **Voicemeeter client slots.** Voicemeeter accepts a limited number of remote clients (the "R" indicators). Apps
  that crash or get killed keep their slot until Voicemeeter restarts. If Voicemeeter drops the plugin's session,
  the plugin notices and logs in again on its own.

# 6. How to contribute?

Just fork the repository and create PR's.

> [!NOTE]
> We're using [release-please](https://github.com/googleapis/release-please) to optimal release the library.
> release-please is following the [conventionalcommits](https://www.conventionalcommits.org) specification.
