using Libreglot.Application.Abstractions;
using Libreglot.Application.Audio;

namespace Libreglot.Application.Tests.Audio;

public class LinePlaybackTests
{
    private static readonly LineAudio Line = new("ben", "Good morning.", "0123456789abcdef.mp3", VoiceGender.Male);

    [Fact]
    public async Task The_recorded_file_plays_first()
    {
        var audio = new FakeAudio(plays: true);
        var speech = new FakeSpeech();

        await CourseAudio.PlayAsync(audio, speech, "en-es", "en-US", Line, rate: 0.7);

        Assert.Equal(["_content/Libreglot.Shared/audio/en-es/0123456789abcdef.mp3@0.7"], audio.Played);
        Assert.Empty(speech.Spoken);
    }

    [Fact]
    public async Task Without_the_file_the_system_voice_reads_it_with_the_speaker_gender()
    {
        var audio = new FakeAudio(plays: false);
        var speech = new FakeSpeech();

        await CourseAudio.PlayAsync(audio, speech, "en-es", "en-US", Line, rate: 1, speechRate: 0.9);

        Assert.Single(audio.Played);
        Assert.Equal(["Good morning.|en-US|0.9|Male"], speech.Spoken);
    }

    [Theory]
    [InlineData("Microsoft Zira - English (United States)", VoiceGender.Female)]
    [InlineData("Microsoft Aria Online (Natural) - English (United States)", VoiceGender.Female)]
    [InlineData("Google UK English Female", VoiceGender.Female)]
    [InlineData("Samantha", VoiceGender.Female)]
    [InlineData("Amélie", VoiceGender.Female)]
    [InlineData("Microsoft Denise Online (Natural) - French (France)", VoiceGender.Female)]
    [InlineData("Microsoft David - English (United States)", VoiceGender.Male)]
    [InlineData("Google UK English Male", VoiceGender.Male)]
    [InlineData("Daniel", VoiceGender.Male)]
    [InlineData("Thomas", VoiceGender.Male)]
    [InlineData("Microsoft Henri Online (Natural) - French (France)", VoiceGender.Male)]
    [InlineData("Google US English", VoiceGender.Unknown)]
    [InlineData("en-us-x-sfg-local", VoiceGender.Unknown)]
    public void System_voice_gender_is_read_from_its_name(string name, VoiceGender gender)
    {
        Assert.Equal(gender, VoiceNames.GenderOf(name));
    }

    private sealed class FakeAudio(bool plays) : IAudioPlayer
    {
        public List<string> Played { get; } = [];

        public Task<bool> TryPlayAsync(string url, double rate = 1, IProgress<double>? progress = null, CancellationToken ct = default)
        {
            Played.Add(FormattableString.Invariant($"{url}@{rate}"));
            return Task.FromResult(plays);
        }
    }

    private sealed class FakeSpeech : ISpeechService
    {
        public List<string> Spoken { get; } = [];

        public Task SpeakAsync(string text, string locale, double rate = 1, IProgress<double>? progress = null,
            VoiceGender gender = VoiceGender.Unknown, CancellationToken ct = default)
        {
            Spoken.Add(FormattableString.Invariant($"{text}|{locale}|{rate}|{gender}"));
            return Task.CompletedTask;
        }
    }
}
