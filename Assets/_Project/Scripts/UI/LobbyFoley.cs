using System.Collections.Generic;
using HijackHighway.Core;
using HijackHighway.Systems.Audio;

namespace HijackHighway.UI
{
    /// Sounds for the moves of the riders in lobby and shop, at the marks of their clips (Resources/Audio/Comic).
    /// Kitsune and Skyfang have theirs in KitsuneFlames and SkyfangTide. The times were measured on the clips; change both together.
    internal sealed class LobbyFoley
    {
        private readonly struct Cue
        {
            internal readonly float At, Gain, Pitch;
            internal readonly string Sound;
            internal Cue(float at, string sound, float gain, float pitch = 1f) { At = at; Sound = sound; Gain = gain; Pitch = pitch; }
        }

        private const string Paper = "Paper";                   // the sheet the menus slide with

        // His bag goes up and comes down three times; the last time the whistle makes him miss it.
        private static readonly Cue[] Bag = {
            new(1.00f, "Toss", .35f), new(1.45f, "Catch", .45f), new(1.93f, "Toss", .45f, .94f), new(2.40f, "Catch", .55f, .96f),
            new(2.60f, "Toss", .40f, 1.04f), new(3.45f, "Spill", .75f) };
        private static readonly Cue[] Wash = {
            new(1.63f, "Step", .40f), new(1.83f, "Step", .40f, 1.07f), new(2.03f, "Step", .40f), new(2.23f, "Step", .40f, 1.07f), new(2.47f, "Step", .45f, .95f),
            new(2.64f, "Wipe", .40f), new(3.17f, "Wipe", .40f, 1.08f), new(3.70f, "Wipe", .40f, .96f), new(5.05f, "Wipe", .30f, .92f), new(6.75f, "Wipe", .25f, 1.04f),
            new(8.17f, "Step", .30f), new(8.40f, "Step", .30f, 1.07f), new(8.60f, "Step", .33f), new(8.80f, "Step", .33f, 1.07f), new(9.03f, "Step", .36f), new(9.47f, "Step", .40f, .95f) };

        private static readonly Dictionary<string, Cue[]> Scores = new Dictionary<string, Cue[]>
        {
            // Lands, spins on one foot, shoots with her finger.
            { "Rogue_SelectIntro", new Cue[] { new(.20f, "Land", .60f), new(1.18f, "Spin", .50f), new(1.67f, "Step", .50f), new(2.10f, "Finger", .60f) } },
            // Lands with his wings out, flexes twice, points at us.
            { "Chicken_SelectIntro", new Cue[] { new(.08f, "Flap", .50f), new(.20f, "Land", .60f, .94f), new(1.27f, "Flex", .45f), new(1.57f, "Flex", .45f, 1.12f), new(2.05f, "Cluck", .60f) } },
            // Lands, fist into her palm, goggles down, a pump of the fist, goggles up.
            { "Ember_SelectIntro", new Cue[] { new(.20f, "Land", .60f), new(1.19f, "Punch", .70f), new(2.55f, "Goggles", .60f), new(2.95f, "Spin", .25f, 1.2f), new(4.38f, "Goggles", .50f, 1.15f) } },
            { "Chicken_LobbyChase", Chase(new[] { 3.70f, 4.10f, 4.23f, 4.37f, 4.53f, 4.67f, 4.80f, 4.95f }, new[] { 6.20f, 6.33f, 6.47f, 6.60f, 6.73f, 6.90f, 7.13f }, 1.15f, new Cue(10.25f, "Munch", .60f)) },
            // No last note for him: he only gets his breath back.
            { "Thief_LobbyChase", Chase(new[] { 3.70f, 4.10f, 4.30f, 4.47f, 4.63f, 4.80f, 5.00f }, new[] { 6.37f, 6.57f, 6.73f, 6.90f, 7.13f, 7.40f }, 1f, null) },
            { "Rabbit_LobbyChase", Chase(new[] { 3.73f, 3.90f, 4.10f, 4.30f, 4.50f, 4.70f, 4.90f, 5.10f }, new[] { 6.33f, 6.53f, 6.73f, 6.90f, 7.13f, 7.37f }, 1f, new Cue(10.25f, Paper, 1f)) },
            // The officer in the acts of the two, as in an old cartoon: he wonders at the fin, loses his cap and runs; he hugs a flame, wonders, and his cap burns.
            { SkyfangTide.Hunt, new Cue[] { new(5.20f, "CopHuh", .50f), new(7.10f, "CopPop", .70f), new(7.60f, "CopJump", .55f), new(8.50f, "CopRun", .55f) } },
            { KitsuneFlames.Decoy, new Cue[] { new(3.95f, "CopRun", .45f, 1.1f), new(5.15f, "CopHug", .55f), new(6.30f, "CopHuh", .50f), new(8.20f, "CopJump", .55f), new(8.60f, "CopRun", .55f, 1.1f) } },
        };

        private static readonly Cue[] AnyChase = Chase(new[] { 3.70f, 4.10f, 4.30f, 4.47f, 4.63f, 4.80f, 5.00f }, new[] { 6.37f, 6.57f, 6.73f, 6.90f, 7.13f, 7.40f }, 1f, new Cue(10.25f, Paper, 1f));

        // Off with him, the officer after him, and back alone, louder with every step. At the end he puts the last note away, if he has one.
        private static Cue[] Chase(float[] off, float[] back, float pitch, Cue? note)
        {
            var list = new List<Cue>(Bag);
            for (int i = 0; i < off.Length; i++) list.Add(new Cue(off[i], "Step", .45f - .03f * i, pitch * (i % 2 == 0 ? 1f : 1.07f)));
            for (int i = 0; i < back.Length; i++) list.Add(new Cue(back[i], "Step", .20f + .04f * i, pitch * (i % 2 == 0 ? 1f : 1.07f)));
            list.Add(new Cue(4.15f, "CopRun", .50f));               // the officer after him
            if (note.HasValue) list.Add(note.Value);
            return list.ToArray();
        }

        private static Cue[] Score(string clip) => clip == null ? null : Scores.TryGetValue(clip, out var own) ? own :
            clip.EndsWith(GraffitiWash.Take) ? Wash : clip.EndsWith(GraffitiChase.Take) ? AnyChase : null;

        private string clip;
        private Cue[] score;
        private float heard = -1f;

        /// clip is null while only the idle plays.
        internal void Tick(string playing, float t)
        {
            if (playing != clip || t < heard)
            {
                clip = playing;
                score = Score(clip);
                heard = -1f;
            }
            if (score != null)
                foreach (var cue in score)
                    if (cue.At > heard && cue.At <= t) Play(cue);
            heard = t;
        }

        private static void Play(Cue cue)
        {
            if (cue.Sound != Paper) AudioService.Comic(cue.Sound, cue.Gain, cue.Pitch);
            else if (ServiceLocator.TryGet<IAudioService>(out var audio)) audio.PlayPaperSlide();
        }
    }
}
