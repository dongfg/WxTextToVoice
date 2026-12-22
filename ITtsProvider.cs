using NAudio.Wave;

internal record Voice(string Id, string Name);
internal record Speech(byte[] Pcm, WaveFormat Format)
{
    public TimeSpan Duration => TimeSpan.FromSeconds((double)Pcm.Length / Format.AverageBytesPerSecond);
}

internal interface ITtsProvider
{
    string Id { get; }
    string Name { get; }
    string Description { get; }
    Voice[] Voices { get; }
    Task<Speech> GenerateAsync(string text, string voice, double rate, CancellationToken token);
}
