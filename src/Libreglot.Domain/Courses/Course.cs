namespace Libreglot.Domain.Courses;

/// <summary>A learning path: the language being learned (<see cref="Target"/>) taught from the learner's language (<see cref="Native"/>).</summary>
public sealed class Course
{
    public Course(Language target, Language native, string title, string description, string greeting,
        IReadOnlyDictionary<string, string>? speakers = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(native);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);

        if (target.Code == native.Code)
            throw new ArgumentException("A course must teach a language different from the learner's.", nameof(native));

        Target = target;
        Native = native;
        Title = title;
        Description = description;
        Greeting = string.IsNullOrWhiteSpace(greeting) ? title : greeting;
        Speakers = speakers is null
            ? new Dictionary<string, string>()
            : speakers.ToDictionary(kv => kv.Key.Trim().ToLowerInvariant(), kv => kv.Value);
    }

    /// <summary>"{target}-{native}", e.g. "en-es". Also the content folder name.</summary>
    public string Id => $"{Target.Code}-{Native.Code}";

    public Language Target { get; }
    public Language Native { get; }
    public string Title { get; }
    public string Description { get; }

    /// <summary>Short welcome line written in the target language, e.g. "Let's practice English!".</summary>
    public string Greeting { get; }

    /// <summary>Display names of the story characters by speaker id, e.g. "sofia" → "Sofía". The narrator has none.</summary>
    public IReadOnlyDictionary<string, string> Speakers { get; }

    public string? SpeakerName(string? speaker) =>
        speaker is not null && Speakers.TryGetValue(speaker, out var name) ? name : null;
}
