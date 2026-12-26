# Measuring on a phone over Wi-Fi

For test builds made from a disposable copy only. The recorder sleeps until it is opened with a link, then sends numbers to the laptop while someone plays. Nothing leaves the home network. What cannot be sent stays on the phone and goes out with the next recording.

| File | Goes to |
|---|---|
| `PerfLink.cs` | `Assets/` of the copy |
| `PerfProbe.mm` | `Assets/Plugins/iOS/` of the copy (heat, low power mode, memory, and the link, which Unity 6000.3.10f1 loses) |
| `IosBuild.cs` | `Assets/Editor/` of the copy. Exports the Xcode project and adds the link `hijackhighway://`, the Wi-Fi permission text and frame timing |
| `phone_receiver.cjs` | runs on the laptop |
| `phone_read.py` | sums a recording up |

## One recording

1. On the laptop: `node phone_receiver.cjs 8017 phone.log 6`. It prints the laptop's addresses and stops after six quiet minutes.
2. Phone on the same Wi-Fi, charger out, Low Power Mode off. Open `http://<laptop address>:8017` in Safari and press the yellow button. Allow the local network once.
3. A small REC label with the frame rate shows at the bottom left. Green means the numbers arrive, orange means they wait on the phone.
4. Play for about ten minutes, then `python phone_read.py phone.log`.

A web build records with `?measure=<laptop address>:8017`. Heat and memory are iPhone only.

## Fields

One `fps` line every two seconds: frame rate, median, P95, P99 and longest frame in ms, frames over 20, 34 and 50 ms, time of processor, graphics chip and render thread, what the player was doing, metres, memory, collections, heat (0 normal to 3 critical), battery, quality level and render scale. One `hitch` line for every frame over 45 ms with the state before and after it.
