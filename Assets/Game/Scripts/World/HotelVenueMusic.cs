using System;
using UnityEngine;

// Two original eight-bar miniatures in 3/4. Offsets are eighth notes.
// Sample the tail across the loop boundary, so the final chord can ring out.
internal static class HotelVenueMusic
{
    private const int Rate = 22050;
    private static readonly int[,] Chords = {
        {48, 55, 64}, {47, 55, 62}, {45, 52, 60}, {43, 52, 59},
        {41, 53, 57}, {40, 55, 60}, {38, 53, 57}, {43, 53, 59}
    };
    private static readonly int[,] Piano = {
        {76, 0, 79, 81, 79, 76}, {74, 0, 71, 0, 74, 76},
        {72, 0, 76, 79, 76, 72}, {71, 0, 0, 67, 71, 0},
        {69, 72, 77, 0, 76, 72}, {67, 0, 72, 76, 79, 0},
        {77, 0, 74, 72, 69, 65}, {67, 0, 71, 74, 72, 0}
    };
    private static readonly int[,] Garden = {
        {0, 67, 72, 0, 76, 0}, {74, 0, 0, 71, 67, 0},
        {0, 64, 69, 0, 72, 0}, {71, 0, 67, 0, 0, 0},
        {0, 69, 72, 0, 77, 0}, {76, 0, 0, 72, 67, 0},
        {0, 65, 69, 0, 74, 0}, {71, 0, 72, 0, 0, 0}
    };

    internal static AudioClip Create(HouseVenue venue)
    {
        bool salon = venue == HouseVenue.Piano;
        int step = salon ? Rate / 3 : Rate * 3 / 8;
        var data = new float[48 * step];
        var tune = salon ? Piano : Garden;
        for (int bar = 0; bar < 8; bar++)
        {
            int start = bar * 6 * step;
            Note(data, start, Chords[bar, 0], .17f, 3.8);
            for (int beat = 1; beat <= 2; beat++)
            {
                int pos = start + beat * 2 * step;
                Note(data, pos, Chords[bar, 1], .086f, 5);
                Note(data, pos + 245, Chords[bar, 2], .075f, 5);
            }
            for (int j = 0; j < 6; j++)
                if (tune[bar,j] != 0)
                    Note(data, start + step * j, tune[bar,j], j % 2 == 0 ? .27f : .21f, salon ? 3.1 : 5.7);
        }
        var clip = AudioClip.Create(salon ? "Old Town | Salon Waltz" : "Old Town | Tea for Two Tables",
            data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static void Note(float[] data, int start, int midi, float gain, double decay)
    {
        double omega = 2 * Math.PI * 440 * Math.Pow(2, (midi - 69) / 12.0) / Rate;
        // Rotate a damped oscillator. No trig calls or allocations per sample.
        double d = Math.Exp(-decay / Rate), c = Math.Cos(omega) * d, s = Math.Sin(omega) * d;
        double x = 1, y = 0;
        int cursor = start;
        for (int i = 0; i < Rate * 2; i++)
        {
            double next = c * x - s * y;
            y = s * x + c * y;
            x = next;
            float attack = i < 155 ? i / 155f : 1f;
            data[cursor] += gain * attack * (float)(y + .53 * x * y + .07 * y * (3 * x * x - y * y));
            if (++cursor == data.Length) cursor = 0;
        }
    }
}
