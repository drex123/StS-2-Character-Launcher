# Characters for Slay the Spire 2

[Українська](README.md) | **English**

This repository holds character mods and a **launcher** that downloads them and turns them on and off for you.

If you want to make a hero of your own, there is the [**Hero Studio**](#hero-studio).

The launcher and the studio have a Ukrainian interface, so this page gives the Ukrainian button labels with a translation. The characters themselves are in English when the game is set to English.

<!-- characters -->
| | Character | Version | Description |
|---|---|---|---|
| <img src="characters/Kaidannyk/preview.png" width="220"> | **The Chainbearer** | 0.8.13 | A prisoner in a ragged robe. His chains either protect him or bind and tear his enemies. 91 cards, his own relics and potions. |
| <img src="characters/Kotlyar/preview.png" width="220"> | **The Boilermaker** | 0.8.23 | Empty plate armor with a steam engine on its back and a gun under its arm. Pressure strengthens every hit, Ammo is spent on Shots. 91 cards, 9 relics, 3 potions. |
| <img src="characters/Severyn/preview.jpg" width="220"> | **Severyn** | 0.9.14 | A vampire nobleman with two forms. He wounds his enemies, drinks their blood and lets out the beast within. 91 cards, 9 relics, 3 potions. |
<!-- /characters -->

## How to play

1. Download [STS2-Launcher.exe](https://github.com/drex123/StS-2-Character-Launcher/releases/latest/download/STS2-Launcher.exe) from the [latest release](https://github.com/drex123/StS-2-Character-Launcher/releases/latest) and put it in a folder of its own.
2. Run it. The launcher finds the Steam game by itself.
3. Tick the characters you want and press **Грати з модами** (Play with mods). On the first start the game itself asks whether to allow mods.

The **Чиста гра** (Clean game) button starts the game with no mods at all. The game keeps separate saves for the clean game and for the game with mods.

You need Windows 10 or 11 and the Steam version of the game. Windows may warn you about an unknown publisher, because the program is not signed. Its source code is in the [launcher](launcher) folder.

The characters work on both the regular version of the game (0.111.1) and the beta (0.115.0 and newer). Before every start the launcher checks which version is installed and turns on the matching build of each character. So after changing the version in Steam, start the game through the launcher.

In co-op all players must have the same game version, the same mods and the same ticks.

## Updates

The launcher checks for new character versions at startup and every half hour. If **Автооновлення персонажів** (Update characters automatically) is ticked, which it is by default, it installs new versions of the characters you selected once the game is closed. You can also update a character by hand with the button on its card. The look of the counters you set up in the Hero Studio is kept after an update (since launcher 1.6.1).

Since version 1.3.0 the launcher updates itself too: at startup it downloads the new version and restarts. You can turn this off in the settings; a button **Оновити лаунчер** (Update the launcher) then appears. Version 1.2.0 or older has to be replaced by hand once.

## Character page

Click a character's picture or **Картки й опис** (Cards and description). There you will find:

- the hero in motion: both forms, if the hero has two, and all animations;
- all cards, with search, filters, sorting and a view of the upgrades;
- relics, potions, the starting deck and explanations of the keywords.

The texts on these pages are in Ukrainian.

If the author has not published the cards, the launcher can read them from the installed mod. This runs in the background: the game does not open, and you can go on using the launcher.

## Authors

The launcher groups characters by author. Two are connected from the start:

- [drex123/StS-2-Character-Launcher](https://github.com/drex123/StS-2-Character-Launcher)
- [bioharlok-maker/StS2-char](https://github.com/bioharlok-maker/StS2-char)

You can add others in the settings, one repository per line. A mod is a program, so add only authors you trust.

## Ticks

| Tick | What it does |
|---|---|
| Усіх персонажів (All characters) | The game's own heroes are available at once |
| Усі режими (All modes) | Opens the daily, custom and other modes |
| Усі піднесення (All ascensions) | Up to level 10 for every hero |
| Усі карти, реліквії та зілля (All cards, relics and potions) | Runs can contain everything that is normally unlocked over time |
| Увесь компендіум (Whole compendium) | Shows all cards, relics and potions |
| Пропускати заставку (Skip the intro) | The menu opens faster |

The ticks do not change your saved progress.

## Ukrainian translation

The main screen has two switches. You can turn on one, both or neither.

| Switched on | Start with mods | Clean game |
|---|---|---|
| Мод (Mod) | A separate language, “Українська” | The language you had before the translation |
| Заміна (Replacement) | Ukrainian texts in place of the Russian ones | Ukrainian texts in place of the Russian ones |
| Both | A separate language, “Українська” | Ukrainian texts in place of the Russian ones |
| Neither | The language you had before the translation | The language you had before the translation |

The launcher switches the language before the game starts. If you choose another language in the game, the launcher leaves it alone until you choose Ukrainian again or turn a switch on. In co-op the other players do not need the translation mod. When you turn it off, your previous language comes back, and so do your own files, if there were any.

The translation works on both the regular version of the game (0.111.1) and the beta (0.115.0). Some cards, relics and effects differ between them, so the launcher installs the texts for your version and replaces them when the version changes.

The translation is based on the work of [mikroarhitektura](https://github.com/mikroarhitektura/sts2-ukrainian-localization), licensed under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), with changes. The launcher and the Ukrainian translation in modded games use [Vatra Slab v3](launcher/ukrainian-mod/fonts), based on Kreon and licensed under SIL OFL 1.1.

**Without the launcher** — [download the Ukrainian language mod with its bundled font](https://raw.githubusercontent.com/drex123/StS-2-Character-Launcher/main/translation/UkrainianLanguage-1.0.11-Mod.zip). Extract the `mods` folder into the game directory. Start the game with mods enabled and select “Українська”. This archive is only for the beta 0.115.0; on the regular version use the launcher.

[Standalone Vatra Slab v3 for other translations](https://raw.githubusercontent.com/drex123/StS-2-Character-Launcher/main/translation/Vatra-Slab-v3-Spacing.zip) includes the fonts, spacing module and source code. Do not enable it alongside our language mod.

## Hero Studio

A program for making a new character or changing an existing one. No coding needed.

1. Download [STS2-HeroStudio.exe](STS2-HeroStudio.exe) (the **Download raw file** button) and put it in a folder of its own. The studio keeps your projects next to it, in the `EditorData` folder.
2. Run it and press **Новий персонаж** (New character). The studio immediately makes a hero that can be put into the game: 23 cards, a relic, powers, a potion and movements.
3. Change whatever you like and press **Вставити в гру** (Put into the game). The game must be closed at that moment.

| Section | What you can do |
|---|---|
| Figure and animations | Add a picture or an archive of parts from Spine (for example from Ludo), move parts and joints, add, remove and restore parts, change and create animations and effects, including ones with your own pictures. You can hear the hero's sounds along with the animation and see on the timeline when they play |
| Interface | View and change the counters shown in combat and their animations: place, size, color, pictures, movements. You can add your own picture or text (for the Boilermaker also a pipe or a hose) and remove what you do not need. Works for heroes whose mod supports it (currently the Boilermaker, the Chainbearer and Severyn) |
| Cards, relics, powers, potions | Build the action from ready-made blocks: damage, Block, effects, conditions, repeats, events. The description is written automatically, in Ukrainian |
| Sounds and texts | Add MP3, WAV or OGG files, change the hero's lines |

**Heroes of the game and of other mods.** Press **Прочитати дані з гри** (Read data from the game). This runs in the background: the game does not open, and you can go on using the studio. After that you can change cards, relics, powers, potions and the starting deck. The changes are saved as a separate mod, `HeroEdits`; the game's files stay as they are. The studio does not change the movements of the original heroes.

**Sharing a hero.** The **Зберегти мод у ZIP** (Save the mod as ZIP) button makes an archive to unpack into the game's `mods` folder. You can publish a hero on GitHub through the launcher, as described below.

**Updates.** Since version 1.0.1 the studio updates itself: it checks GitHub at startup and every half hour. You can turn this off in the settings; a button **Оновити** (Update) then appears. Version 1.0.0 has to be replaced by hand once; leave the `EditorData` folder where it is.

You need Windows 10 or 11 and the Microsoft Edge WebView2 Runtime (Windows 11 already has it). The program is not signed, so Windows or an antivirus may warn you about an unknown publisher. Its source code is in the [editor](editor) folder.

## How to add a new character

The easiest way is through the launcher: **Налаштування → Додати персонажа в репозиторій…** (Settings → Add a character to a repository…). Choose the mod folder, a picture and your repository. The launcher packs the mod, updates the list and publishes it on GitHub. You need [Git](https://git-scm.com) and write access to the repository. An empty repository works too.

The mod's identifier (`id`) must be unique among all authors.

The same from the command line:

```
STS2-Launcher.exe --pack "<mod folder>" "<picture>" "<local copy of the repository>" "<description>" "<name>" --push
```

Without `--push` the files are only prepared and nothing goes to GitHub.

Cards and animations for the character page (this version of the mod must be installed in the game):

```
STS2-Launcher.exe --gallery "<local copy of the repository>" <Id>
```

Names of forms and animations and your own explanations can be added in `characters/<Id>/about.json`; Severyn has an example. Run the command again after changing this file.

Requirements for a mod: the folder contains `<Id>.json` with the fields `id`, `version` and `name`, as well as `<Id>.dll` and, if needed, `<Id>.pck`. To update, raise `version` and add the mod again.

If the regular version and the beta need different `<Id>.dll` files, put them into `builds/<from>-<below>/` or `builds/<from>/` inside the mod folder, for example `builds/0.111.1-0.113.0/<Id>.dll` (0.111.1 or newer, but older than 0.113.0) and `builds/0.115.0/<Id>.dll`. The launcher copies the right file next to `<Id>.json` and writes the matching `min_game_version` there.

What is where:

- `characters/<Id>/`: the description `character.json`, a picture and the mod's archive, split into parts of up to 45 MB (GitHub does not accept files over 100 MB).
- `gallery.zip` and `motion.zip` beside them: cards and animations for the character page.
- `README.en.md`: this file. `python launcher/readme_en.py` updates its table of characters after a mod has been added; write the English description of a new character in that script.
- `catalog.json`: the list for the launcher. The launcher makes it; do not edit it by hand.
- `launcher/`: the source code of the launcher and of the mod behind the ticks.

## Building the launcher

You need the .NET SDK, Python and the installed game.

```
cd launcher
python options-mod/build.py "<game folder>"
python gallery-mod/build.py "<game folder>"
python ukrainian-mod/build.py "<game folder>"
dotnet build -c Release
```

The first three commands make two libraries each: for the installed beta and for the regular game. `launcher/stable.py` downloads the description of the regular game's libraries from nuget.org once.

To publish a new version, raise `Version` in `SeverynLauncher.csproj`, build the program and run `bin\Release\net48\STS2-Launcher.exe --release "<local copy of the repository>"`. The command updates `STS2-Launcher.exe` and `launcher.json`, which tells other launchers about the update. Before that, run `powershell -File launcher/test.ps1`: it checks installing and updating in temporary folders.

## A new version of the translation

```
python translation/build.py "<folder or ZIP>" --version 1.6.0 --game "<game folder>"
```

It needs tables with the same names as in the game (`cards.json`, `relics.json` and so on), as a plain list of `"KEY": "text"`, in UTF-8. You can give only the changed files or texts: the rest is taken from the previous version. Plurals: `{Cards:plural(ru):карту|карти|карт}`. The command compares the texts with the game's English ones and writes nothing if there are errors: a broken file, unknown values in braces, unclosed tags or the wrong number of plural forms. With `--check` it only checks.

The main texts are written for the beta. Those that are different in the regular game lie separately in the archive: `builds/0.111.1-0.113.0/texts/cards.json` and so on, with only the keys that are needed. To change them, give a folder with the same subfolders; `--stable "<folder of the regular game>"` compares them with that game's English texts.

## Building the studio

You need the .NET SDK, Python and the installed game.

```
pip install pyinstaller pywebview pillow numpy
python editor/kit/build.py
python editor/build_exe.py
```

To publish a new version, raise `VERSION` in `editor/studio.py` and build the program. `studio.json`, which tells other copies of the studio about the update, is updated together with the exe.

## The Boilermaker's sounds

The sounds of shots, blows and steam are mixed from several sources:

- [Pixabay](https://pixabay.com/sound-effects/), by Universfield, SoundTaker, Dragon-Studio and freesound_community, [Pixabay Content License](https://pixabay.com/service/license-summary/);
- CC0 libraries on archive.org: The Free Firearm Sound Effects Library (Still North Media), SSE Library and Red Library (USC Cinema / Sunset Editorial);
- the mod author's own sounds.

The full list with links and changes (in Ukrainian): [characters/Kotlyar/SOUNDS.md](characters/Kotlyar/SOUNDS.md).

## The Chainbearer's sounds

All the sounds are original: the mod author made them for this hero with a sound generator and software synthesis. Details (in Ukrainian): [characters/Kaidannyk/SOUNDS.md](characters/Kaidannyk/SOUNDS.md).

---

An unofficial fan project, not affiliated with Mega Crit. Slay the Spire 2 belongs to Mega Crit.
