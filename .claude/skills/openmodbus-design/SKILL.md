---
name: openmodbus-design
description: The visual style of OpenModbus - white canvas, one blue accent, pill buttons, rounded cards, calm type - applied to Avalonia. Use it whenever you create, change or restyle a screen, a view, a component, a style or a theme of the desktop app, including .axaml files, colors, fonts, spacing and icons, even when the request does not mention design. It takes precedence over frontend-design in this repository. Do not use it for work with no visual result, such as Domain, Application or Infrastructure code.
---

# OpenModbus design

[DESIGN.md](DESIGN.md) holds the source style: tokens in its header, reasons in its text. It describes the marketing pages of another company. This file says what OpenModbus takes from it and how that becomes Avalonia. Where the two differ, this file wins.

## Before you start

1. Read the header of DESIGN.md (`colors`, `typography`, `rounded`) and the sections about the parts you will build.
2. Read `.claude/rules/ui-components.md` and look at `src/OpenModbus.Desktop/Components/Ui/`. Extend a part that exists before you create one.
3. Restyle only what the task covers. A redesign of other screens is a separate request.

## What to take, and what not

| Take | Leave out |
| --- | --- |
| Colors, radius scale, 4 px spacing unit, modest weights, one accent | Hero bands, CTA bands, footers, pricing tiers, 96 px sections, 44 to 80 px headlines |
| Pill for buttons and badges, 12 px for inputs, large radius for cards | Decorative illustrations and stacked, rotated mockup cards |
| Flat surfaces separated by hairlines | The name, logo and typefaces of the original company, which are theirs |

The source itself says that its density stops at the login. This app is the dense side: it shows many values in a small window.

## Tokens

Define every color once, as a resource with a light and a dark value, in `Components/Ui/Tokens.axaml` (`ResourceDictionary.ThemeDictionaries`, keys `Light` and `Dark`), included by `App.axaml`. Views and styles use `{DynamicResource ...}`: never a hex value, and no new use of a Fluent `System...` color.

| Resource | Light | Dark | Use |
| --- | --- | --- | --- |
| `CanvasBrush` | `#ffffff` | `#0a0b0d` | Window |
| `SurfaceBrush` | `#f7f7f7` | `#16181c` | Cards, list background |
| `SurfaceStrongBrush` | `#eef0f3` | `#2a2d33` * | Secondary button, badge, inactive cell |
| `HairlineBrush` | `#dee1e6` | `#2a2d33` * | Dividers, card border |
| `InputBorderBrush` | `#7c828a` | `#7c828a` | Input border |
| `InkBrush` | `#0a0b0d` | `#ffffff` | Titles, values, input text |
| `BodyBrush` | `#5b616e` | `#a8acb3` | Labels, hints, secondary text |
| `PrimaryBrush` | `#0052ff` | `#0052ff` | Fill of the main action and of an active state |
| `PrimaryPressedBrush` | `#003ecc` | `#003ecc` | The same, while pressed |
| `OnPrimaryBrush` | `#ffffff` | `#ffffff` | Text on the two above |
| `ScrimBrush` | `#800a0b0d` * | `#b30a0b0d` * | Layer over the window behind a question |
| `SuccessBrush` | `#047a48` * | `#05b169` | Success text |
| `WarningBrush` | `#805300` * | `#f0b429` * | Text of a state that may solve itself |
| `ErrorBrush` | `#cf202f` | `#f0616d` * | Error text |
| `SuccessSurfaceBrush` | `#e3f5ec` * | `#0d2a1e` * | Fill of a badge, under the text of the same tone |
| `WarningSurfaceBrush` | `#fdf1d8` * | `#33270a` * | The same |
| `ErrorSurfaceBrush` | `#fdebec` * | `#3a1619` * | The same |

`*` is not in DESIGN.md. It was added because the source has no value for that case or its value is too hard to read.

Contrast rules behind the table:

- Text needs 4.5:1 against its background, and the border of an input 3:1. Compute the ratio of any new pair.
- `#7c828a` is too light for text on white, so secondary text uses `BodyBrush`.
- `#0052ff` is too dark for text on the dark canvas. There, it is only a fill; text and links use `InkBrush`.
- Success, warning and error color text, never a button or a background. The only exception is the badge, with the surface of its tone.

## Type

- **Interface:** Inter. **Every number read from a device, address or bit:** JetBrains Mono, so that digits line up in columns.
- Both are under the SIL Open Font License. Ship them with the app, because a user's system may not have them. `Avalonia.Fonts.Inter` provides Inter in the version of Avalonia in use. JetBrains Mono goes in `src/OpenModbus.Desktop/Components/Ui/Fonts/` with its license file.

| Role | Size | Weight |
| --- | --- | --- |
| Screen title | 24 | 400 |
| Card title | 16 | 600 |
| Body, input, button | 14 | 400; button 600 |
| Label, hint, error, table header, badge | 12 | 400; header and badge 600 |
| Values | 14, monospaced | 500 |

Large text stays at weight 400. Emphasis comes from size and space, not from bold.

## Shape and space

| Part | Value |
| --- | --- |
| Button | Height 36, padding 16 horizontal, fully rounded |
| Input and selector | Height 36, padding 12 horizontal, radius 12 |
| Card | Padding 16, radius 16, 1 px hairline, no shadow |
| Badge | Padding 10 by 2, fully rounded |
| Bit cell | 20 by 20, radius 4 |
| Table row | At most 28 high, hairline between rows |
| Gaps | 4, 8, 12, 16 or 24 only |

## Parts

- **Button:** one `Default` (blue) per card, for its main action. The others are `Outline`, which this style draws as the soft gray fill of `button-secondary-light`. A destructive variant is added when a screen needs it. Keyboard focus is a 2 px `InkBrush` ring inside the edge, because blue vanishes over the blue fill.
- **Input:** on focus, a 2 px `PrimaryBrush` border that does not move the layout. On error, an `ErrorBrush` border and the message below, in words.
- **State:** always color plus text or shape. An active bit is filled, bold and `1`; `Connected` is written, not only colored.
- **Blue is scarce:** the main action, focus, and what is active. Never decoration, a title or a border at rest.
- **Tables:** numbers in monospace. The header stays in place and only the rows scroll.
- **Badge:** the state of the connection, with a text, an icon and a tone. The icon turns while something is going on.
- **Motion:** only to show progress or a change of state. A change takes 150 ms or less; progress moves for as long as it lasts.

## Avalonia

- `Ui.Button` keeps the style key of the native button, so a selector must say `Button.outline`, not `ui|Button.outline`.
- The Fluent template sets hover, pressed and disabled colors on `/template/ ContentPresenter#PART_ContentPresenter`. A setter on the control alone is lost in those states, so style each one there.
- A binding such as `{Binding !Flag}` breaks the architecture tests. Expose a property with the opposite meaning.
- Every text comes from `Localization/Texts`, in both languages. Portuguese is longer: check that nothing is cut.
- Style belongs in `Components/Ui`. A view arranges parts and does not set colors or font sizes.

## Check before you finish

Look at the result; reading the XAML is not enough. Render the window in a temporary test in `OpenModbus.Desktop.Screens.Tests` with `ScreenRun` and `CaptureRenderedFrame()`, open the images, and delete the test afterwards.

- [ ] Light and dark theme
- [ ] 800 by 600 and 1100 by 700, with the settings, the actions and several rows visible
- [ ] Portuguese and English
- [ ] Empty, running, success and error states, and hover, focus, pressed and disabled controls
- [ ] No hex value or `System...` color added outside `Tokens.axaml`
- [ ] One blue action per card, and no state told by color alone
- [ ] The layout of screens outside the task did not change by accident
- [ ] Build, tests and format pass
