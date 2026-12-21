using UnityEngine;

// One spoken subtitle line: who says it, and what.
//
// ==== WHY ====
//
// Every line was written — and translated — as "Elias: Listen closely...",
// and shown exactly like that: the name glued to the front of the sentence,
// in the same size and colour, wrapping with it. This splits the speaker off
// and shows the name on its own small gold line ABOVE the subtitle, the way
// games normally mark who is talking. The text stays one string per line, so
// none of the existing translations had to change.
//
// The typewriters reveal only the sentence; the name is there from the first
// frame (it is not being "said"). They also call Tick() per revealed letter
// for the optional typing sound.
public static class DialogueLine
{
    private const string NameColour = "#E8C35A";

    // "Elias: Listen closely." -> ("Elias", "Listen closely.")
    // Only a short label counts as a speaker (up to three words, no sentence
    // punctuation), so a sentence that merely contains a colon is left alone.
    public static bool Split(string line, out string speaker, out string body)
    {
        speaker = null;
        body = line ?? "";
        if (string.IsNullOrEmpty(line)) return false;
        // Chinese writes the full-width colon with no space after it:
        // "埃利亚斯：听好了。"
        int c = line.IndexOf(": ", System.StringComparison.Ordinal);
        int gap = 2;
        int cz = line.IndexOf('：');
        if (cz > 0 && (c <= 0 || cz < c)) { c = cz; gap = 1; }
        if (c <= 0 || c > 28) return false;
        string name = line.Substring(0, c).Trim();
        if (name.Length == 0 || name.IndexOfAny(new[] { '.', '!', '?', ',', '<', '>', '[', ']', '。', '！', '？', '，', '；' }) >= 0) return false;
        if (name.Split(' ').Length > 3) return false;
        speaker = name;
        body = line.Substring(c + gap).TrimStart();
        return true;
    }

    // The name line drawn above the subtitle (rich text, prepended to it).
    public static string NamePrefix(string speaker)
    {
        if (string.IsNullOrEmpty(speaker)) return "";
        return $"<size=72%><color={NameColour}><b>{speaker.ToUpper()}</b></color></size>\n";
    }

    // Splits a line into the fixed prefix and the part the typewriter reveals.
    public static void Prepare(string line, out string prefix, out string body)
    {
        if (Split(line, out string speaker, out body)) prefix = NamePrefix(speaker);
        else { prefix = ""; body = line ?? ""; }
    }

    private static float s_lastTick;

    // Soft typing sound, every other letter at most, never on spaces.
    public static void Tick(string body, int revealed)
    {
        if (revealed <= 0 || revealed > body.Length || char.IsWhiteSpace(body[revealed - 1])) return;
        if ((revealed & 1) == 1) return;
        if (Time.unscaledTime - s_lastTick < 0.05f) return;
        var am = AudioManager.Instance;
        if (am == null || !am.HasEvent(AudioID.Dialogue_Tick)) return;
        s_lastTick = Time.unscaledTime;
        am.PlayUI(AudioID.Dialogue_Tick);
    }

    // The speaker's voice murmur at the start of a line, from where they stand.
    public static void Voice(string voiceId, Transform speaker)
    {
        var am = AudioManager.Instance;
        if (am == null || !am.HasEvent(voiceId)) return;
        if (speaker != null) am.PlaySFX3D(voiceId, speaker.position + Vector3.up * 1.6f);
        else am.PlaySFX(voiceId);
    }
}
