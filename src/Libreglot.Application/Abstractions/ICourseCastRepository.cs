using Libreglot.Application.Audio;

namespace Libreglot.Application.Abstractions;

/// <summary>The characters of a course and the gender of their voices (see <see cref="CourseCast"/>).</summary>
public interface ICourseCastRepository
{
    Task<CourseCast> GetAsync(string courseId, CancellationToken ct = default);
}
