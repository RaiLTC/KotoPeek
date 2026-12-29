namespace KotoPeek.Settings;

/// <summary>Whether texts are read by the picked voice or by a random one.</summary>
public enum RandomVoice
{
    Off,
    Any,

    /// <summary>Each character keeps the same random voice for the whole playthrough.</summary>
    PerCharacter
}
