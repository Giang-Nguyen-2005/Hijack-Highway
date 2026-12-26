# Cut-in strips of the eight closing events

Hijack Highway, a portrait mobile game in a manga x comic style. When the closing event of a map starts, a strip slides in at the top of the screen; a second one follows when the player wins. Today they are put together from flat stickers. Draw them as full strips in the style of the old ones.

Look at these first:

- `reference_old_strips.png`: the seven strips already in the game. This is the style to match.
- `reference_layers.png`: how one strip is cut into layers.
- `reference_cars.png` and `../Places/truck.png`: the real vehicles of the game. Keep their shapes and colours.

## Files

Put every file in `Assets/Resources/HighwayUI/CutinsV3/`, named `<id>_<Layer>.png`. The game finds them by name, no code is needed. Do not write `.meta` files, Unity makes them.

| Layer | Content | Needed |
|---|---|---|
| `Background` | torn paper band with ink edge, two colours split by a slanted bar, halftone dots | yes |
| `Subject` | the vehicle with speed lines, no sticker outline | yes |
| `Title` | dark arrow plate with the name and the small line under it | yes |
| `TitleWon` | the same plate with the words of the win. Background and Subject are used again | yes |
| `Foreground` | a few brush arcs in front | no |
| `Accent` | small ink chips | no |

Without `Foreground` or `Accent` the game takes those of an old strip. If one of the four needed files is missing, that strip stays as it is today.

## Canvas

- Every layer is a PNG of exactly 1024 x 344 with a transparent background. All layers share this canvas, so nothing is cropped or moved.
- `Title` and `TitleWon`: inside x 0 to 620, y 60 to 315.
- `Subject`: mostly inside x 440 to 1020, y 15 to 320. Its left part may go behind the plate.
- On a win the game writes the money (for example +100) over x 620 to 930, y 180 to 310. Nothing important there.
- The strip is about 9 cm wide on a phone and stays for 2 seconds: big shapes, thick ink, few details.
- Keep a file under 450 KB.

## Style

- Ink `#15182d` for outlines and plates, cream `#fff1d6` for the paper edge, gold `#ffd034` for the letters.
- Flat colours, one hard shadow, halftone dots, dry brush speed lines. No soft gradients, no glow, no 3D render, no photo texture.
- Letters: Luckiest Guy (`Assets/Art/UI/Luckiest_Guy/`), cream on top and gold below, each letter a little different in size. English only, spelled exactly as in the table.

## The eight strips

| Id | Title / small line | TitleWon / small line | Subject | Ground colours |
|---|---|---|---|---|
| `08_cash_truck` | CASH TRUCK / JUMP ON IT | CASH STOLEN / NICE HEIST | green armoured truck, back door open, notes flying out | green, gold |
| `09_supercars` | SUPERCARS / STEAL ONE | STOLEN! / NICE HEIST | three red supercars side by side, the first one big | orange, red |
| `10_police_block` | POLICE BLOCK / FIND THE GAP | GOT THROUGH / NICE DRIVING | two police cars parked across the road, a narrow gap between them, lights on | blue, red |
| `11_gunship` | GUNSHIP / LEAD IT TO THE POLICE | GUNSHIP GONE / NICE TRICK | teal helicopter diving, red searchlight pointing down left | magenta, red |
| `12_rival_thief` | RIVAL THIEF / CATCH UP WITH HIM | RACE WON / HE IS OUT | the thief (black beanie, red scarf, yellow and black stripes) on the roof of a red supercar, looking back | purple, orange |
| `13_firework_truck` | FIREWORK TRUCK / JUMP ON IT | STOLEN! / NICE HEIST | red truck firing rockets from its load | pink, purple |
| `14_snow_truck` | SNOW TRUCK / JUMP ON IT | STOLEN! / NICE HEIST | blue truck with a yellow plough, snowballs flying off its load | ice blue, white |
| `15_army_truck` | ARMY TRUCK / JUMP ON IT | STOLEN! / NICE HEIST | black armoured army truck, shells flying | sand, dark red |

Make `11_gunship` first and show it to the user. Go on with the others after they say it is good.

## Motion (optional)

The strips move like the old ones by themselves. For a motion of its own add `<id>_Motion.bytes`, little endian:

- float32 length in seconds, then int32 number of frames (60 a second, so .90 s is 55 frames)
- for every frame the five layers in the order Background, Subject, Foreground, Accent, Title, each as four float32: x, y, scale, opacity. x is a part of the width (1 = 1024 px to the right), y a part of the height (1 = 342 px down). At rest a layer is 0, 0, 1, 1.
- The first .30 s are the entrance, the last .20 s the exit. The game stretches only the part between them.

## Check

`python Tools/UI/CutinBrief/check.py` tests names, sizes and free areas and writes `preview.png` with every strip put together. In Unity, in Play mode: HUDView component, menu "Preview Next Closing Event".
