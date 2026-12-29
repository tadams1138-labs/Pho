namespace Pho.Test.Acceptance.Support;

/// <summary>
/// The app's clock during a scenario: real time, shifted by <see cref="Offset"/>, so a scenario
/// can make changes "in the past" through Pho's own services.
/// </summary>
public sealed class TestClock : TimeProvider
{
    public TimeSpan Offset { get; set; }

    public override DateTimeOffset GetUtcNow() => System.GetUtcNow() + Offset;
}
