# Remnant Price Check for Path of Exile 2

Compare **Runeshape Combinations** rewards by stack value or check **Island Rumours** before spending an Expedition Logbook. The overlay uses Windows OCR to read the game screen. Clicks pass through to the game. The app does not read game memory, send keystrokes or select rewards.

[Download the latest release](https://github.com/kitaevoleg/RemnantPriceCheck/releases/latest) · [Price setup](#set-up-remnant-prices) · [Island guide](#check-island-rumours) · [Hotkeys](#hotkeys) · [Troubleshooting](#troubleshooting)

**New in v1.3.0** — The redesigned settings window groups controls into four tabs. Preview badge size, currency icons and item names without launching the game. The scan status and F4–F6 controls stay visible across tabs.

| Tab | What you can do |
| --- | --- |
| General (Основные) | Choose your league and OCR language, refresh prices and configure scanning. |
| Overlay (Оверлей) | Preview a sample badge, adjust its placement and set the left crop for OCR. |
| Rumours | Enable Atlas scanning, browse the 20-island guide and reset area history. |
| Tools (Инструменты) | Open the demo, debug OCR, edit custom prices and view the log. |

## Download and install

Both builds run on **Windows x64** and include .NET. Choose one.

| Download | How to start | Settings and data |
| --- | --- | --- |
| [Single EXE](https://github.com/kitaevoleg/RemnantPriceCheck/releases/latest/download/RemnantPriceCheck.exe) | Run `RemnantPriceCheck.exe`. | `%LOCALAPPDATA%\RemnantPriceCheck` |
| [Portable ZIP](https://github.com/kitaevoleg/RemnantPriceCheck/releases/latest/download/RemnantPriceCheck-Portable-win-x64.zip) | Extract the **entire archive** to a writable folder and run `Portable\RemnantPriceCheck.exe`. | The `Data` folder next to the executable |

Keep your `Data` folder when upgrading Portable. The **Source code** archives on GitHub are for building the app yourself.

- Set PoE2 to **Windowed** or **Windowed Fullscreen**. Exclusive fullscreen can produce a black capture.
- Install Windows OCR for the language used in the game. The app log lists available languages. English works best for matching the English price database. Rumours requires English game text and English OCR.
- The **app interface is in Russian**. This guide pairs English instructions with the labels you will see. The language selector controls OCR only.

## Set up Remnant prices

1. Select your league (**Лига**) and game text language. Wait for the app to show how many prices it loaded from [poe.ninja](https://poe.ninja/poe2). This step requires internet access.
2. Open **Runeshape Combinations** in the game and press **F4**. The game monitor will dim.
3. Draw a rectangle around the entire reward list, including the rune icons on the left, the full item names and both outer rows. Keep chat and inventory outside the rectangle.
4. Drag the middle of the rectangle to adjust it. Press **Enter** or double-click to save. **Esc** cancels.
5. Return to the game. Scanning starts automatically and reuses the saved area next time.

Keep the rune icons **inside** the selection. They help the app identify a single reward. The **left crop** setting (Пропуск иконок слева) only changes what OCR reads. Start at **30%** and press **F3** to check that the quantity and the start of each name are visible.

### Read the price badges

| Indicator | Meaning |
| --- | --- |
| <img src="./exalted.png" width="24" alt="Exalted Orb"> **ex** | Value in Exalted Orbs. |
| <img src="./divine.png" width="24" alt="Divine Orb"> **div** | Stacks worth at least one Divine Orb are shown in div when the conversion is available. |
| Green badge | The highest known stack value. One row wins a tie. |
| Grey badge | Another reward with a known price. |
| **Σ** | Total value of all priced rows, shown in two currencies. Both figures represent the same total. |
| **1 div = … ex** | Exchange rate for your league, when available. |

If one Chaos Orb is worth 12 ex, a stack of 10 is worth 120 ex. It beats a rune worth 95 ex. The total is 215 ex, but if you can pick only one reward, you receive only the selected item or stack.

Prices are estimates. A missing badge can mean a missed line, an unmatched name or an unavailable price. Double-check the item name and quantity before choosing a valuable reward.

## Check Island Rumours

1. Open the **Rumours** tab and turn on **Показывать рейтинг островов в Атласе** (Show island ratings in the Atlas). It is off by default. Keep scanning on with **F5**. Rumours works without F4 calibration or live prices.
2. Press **F7** when starting a **new area**. The app cannot detect when you switch areas. Without a reset, earlier finds will count towards the next recommendation.
3. Open the Atlas and hover over **Uncharted Waters**. Keep the tooltip visible until the app confirms the list across two readings.
4. Move an item in your inventory to reshuffle the rumours, then hover over the same area again. Repeat to discover more islands.

### Read the island overlay

Each row shows a tier, rumour, map and reward. A **?** means the app could not identify the rumour confidently. Island tiers are community estimates and do not depend on league prices.

| On screen | Meaning |
| --- | --- |
| Проверка… | Checking the current reading. Keep the tooltip visible. |
| Открыть | **Open** — at least one island ranks A+ or higher, or the area contains at least four Expedition islands. |
| Сканировать ещё | **Keep scanning** — the current findings do not support a decision yet. |
| Пропустить | **Skip** — the same short list of one or two known islands was confirmed again without meeting the opening criteria. |
| Всего / Экспедиций | Total islands found in this area / Expedition islands found. |
| Без новых | Consecutive complete scans that added no new islands. A stationary tooltip does not increase the count. |
| Ранее в области | Islands found earlier in this area that are absent from the current tooltip. They still count towards the recommendation. |

To count the same list again, wait for the overlay to disappear before hovering again. A new find resets the repeat counter. Hovering over an identified open map shows its own card. The area history stays in memory until you press **F7**, disable Rumours, successfully refresh its ratings or exit the app. OCR can miss an island, so check the tooltip before spending a logbook.

### Browse and update ratings

Open **Island guide** (Справочник островов) to search by map, rumour or reward. Filter by Expedition, boss or unique map. The built-in guide works offline.

**Update Rumours** (Обновить Rumours) downloads the [community spreadsheet](https://docs.google.com/spreadsheets/d/16YU8mSS7TdLPdmOunVjiPn_NrKVGfcnMkuMQDy8jgZA/edit#gid=0) as `rumours.csv` in the data folder. Matching entries can receive updated ratings. Built-in corrections take priority when names differ or a mapping needs manual correction. A failed refresh leaves the previous ratings in place.

### How scanning works

While PoE2 is active, the app checks for **WORLD** or **ATLAS** near the top centre of the game window about once a second. It first reads a colour capture near the cursor at up to 2× magnification, then checks the full game window if needed. OCR runs locally.

The scanner uses **Island Rumours** and **Requires** or **Consumes** to locate three strips of handwriting. It can estimate the header position from the introductory text if the pale title is hard to read. It boosts contrast, retries difficult rows in colour at up to 3× and compares likely names. Weak matches need a second reading.

The Rumours feature draws on [PoeAncientsPriceHelper](https://github.com/pedro-quiterio/PoeAncientsPriceHelper) and [PoE2 Rumours](https://github.com/romabeorn/poe2-rumours) for panel detection, handwriting recognition, island mappings and area recommendations.

## Hotkeys

| Key | Button | Action |
| --- | --- | --- |
| **F3** | Отладка | Toggle Remnant scan boundaries and OCR text. |
| **F4** | Калибровать | Select the Remnant reward area. |
| **F5** | Старт / Стоп | Start or stop scanning for both features. |
| **F6** | Скрыть | Hide Remnant badges until you close and reopen the reward list. |
| **F7** | Новая область | Clear Rumours history for a new area while Rumours is enabled. |

If another application uses a hotkey, use the corresponding button in the main window.

## Settings

- **Badge size and icons** — choose a font size from 10 to 30 (default 16). Toggle both currency icons together.
- **Horizontal offset** — move badges sideways. If space is tight, draw them inside the right edge of the selection.
- **Show matched names** (Показывать найденное название предмета) — check which database entry matched each line.
- **Game focus** — Remnant scanning pauses when you switch away by default. Rumours always requires the game to be active.
- **Follow the game window** — move the selection with the game if calibration attached it to the game window.
- **Count trailing numbers in parentheses** — off by default to avoid treating gem levels as quantities. Ordinary multipliers such as `10x` work without this option.
- **Demo** (Тестовое окно Remnant) — test the price overlay without the game. The demo changes the scan area and disables the focus check. Restore your focus preference and recalibrate with **F4** afterwards.

## Prices and overrides

The app requests prices at startup and every **30 minutes**. Failed or incomplete requests retry after **30 seconds**. Use **Refresh prices** (Обновить цены) for an immediate update. Changing leagues clears the previous league's prices.

The 12 categories are Currency, Runes, Expedition, Verisium, UncutGems, Essences, SoulCores, Ritual, Idols, Fragments, Breach and Delirium.

To set your own prices, click **custom_prices.json**, edit the file, save it and refresh prices. These sample amounts are per item.

```json
{
  "Chaos Orb": 12.5,
  "Farrul's Rune of the Chase": { "exalted": 58 },
  "Astrid's Creativity": { "divine": 1.5 }
}
```

A plain number means ex. Use a decimal point. The app converts currencies when a rate is available. Overrides apply to **all leagues** after market prices load. Remove an entry or save `{}` and refresh to restore market prices.

## Troubleshooting

| Problem | What to check |
| --- | --- |
| Scanning is paused | Return to PoE2. If scanning is stopped, press F5. |
| Waiting for rewards (Ожидание окна выбора наград) | Press F4 and include the pale rows, separators and rune icons. Single rewards also need a visible multiplier in the expected position. |
| Missing item or wrong quantity | Press F3. Reduce the left crop if the first characters are missing. Increase it if icons appear as letters. |
| Unexpected price | Check your league, last refresh, matched item and custom overrides. |
| Badges moved after a display change | Recalibrate with F4 and check the horizontal offset. |
| No badges on ground loot | The scanner only prices the reward selection panel. |
| Rumours is missing | Check English OCR, the Rumours checkbox and game focus. Keep the Atlas title and tooltip footer visible. The calibration message applies only to Remnant prices. |
| Extra islands in the total | Check the earlier finds section. Press F7 when moving to another area. |

**Open data folder** (Открыть папку данных) opens the folder containing `config.json`, `activity.log` and `custom_prices.json`. **Save OCR image** (Снимок OCR в PNG) writes the prepared Remnant region to `debug_ocr.png`. Check for chat or other personal information before sharing a screenshot.

## Build and test

On Windows x64, install the .NET 10 SDK and run [build.cmd](./build.cmd) from the repository root. It publishes two self-contained builds next to the repository.

- `..\Distribution\EXE\RemnantPriceCheck.exe` — single executable.
- `..\Distribution\Portable\` — zip the entire folder before the first launch to avoid distributing personal data.

Run the tests from the repository root with `dotnet run --project Tests`. Add `-- --ocr` to include Windows OCR tests with English OCR installed.

Explore the [capture code](./RemnantPriceCheck.Capture/), [Windows OCR integration](./RemnantPriceCheck.Ocr/), [price matching](./RemnantPriceCheck.Pricing/), [scanning and island history](./RemnantPriceCheck.Scanning/) and [overlay UI](./RemnantPriceCheck.Ui/).
