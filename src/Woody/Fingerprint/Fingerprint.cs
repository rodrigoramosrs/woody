namespace Woody.Fingerprint;

/// <summary>
/// A consistent browser fingerprint: UA, client hints, locale, viewport and
/// hardware signals that agree with each other (mismatches are detectable).
/// </summary>
public class Fingerprint
{
    public string UserAgent { get; set; } = "";
    public string AcceptLanguage { get; set; } = "";
    public string SecChUa { get; set; } = "";
    public string SecChUaMobile { get; set; } = "?0";
    public string SecChUaPlatform { get; set; } = "\"Windows\"";
    public int ViewportWidth { get; set; } = 1920;
    public int ViewportHeight { get; set; } = 1080;
    public int TimezoneOffset { get; set; } = -180;
    public int DeviceMemory { get; set; } = 8;
    public int HardwareConcurrency { get; set; } = 8;
    public int RequestDelayMs { get; set; } = 3000;
}

public class HostFingerprintState
{
    public Fingerprint? LastFingerprint { get; set; }
    public int RequestCount { get; set; }
    public int SuccessCount { get; set; }
    public int BlockCount { get; set; }
    public int ConsecutiveBlocks { get; set; }
    public DateTime? BlockedAt { get; set; }
}
