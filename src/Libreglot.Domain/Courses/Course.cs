namespace Libreglot.Domain.Courses;

/// <summary>A learning path: the language being learned (<see cref="Target"/>) taught from the learner's language (<see cref="Native"/>).</summary>
public sealed class Course
{
    public Course(Language target, Language native, string title, string description, string greeting)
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
    }

    /// <summary>"{target}-{native}", e.g. "en-es". Also the content folder name.</summary>
    public string Id => $"{Target.Code}-{Native.Code}";

    public Language Target { get; }
    public Language Native { get; }
    public string Title { get; }
    public string Description { get; }

    /// <summary>Short welcome line written in the target language, e.g. "Let's practice English!".</summary>
    public string Greeting { get; }
}
