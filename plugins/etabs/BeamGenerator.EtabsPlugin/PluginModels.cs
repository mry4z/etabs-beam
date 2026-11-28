using System.Globalization;
using System.Text.Json.Serialization;

namespace BeamGenerator.EtabsPlugin;

internal sealed record FrameSelection(
    string Name,
    string Guid,
    string Label,
    string Story,
    string Section,
    string DesignOrientation,
    IReadOnlyList<string> Diagnostics
)
{
    public bool Complete => Diagnostics.Count == 0;
}

internal sealed record ModelSnapshot(
    int ProcessId,
    string HostVersion,
    int? HostMajorVersion,
    bool SupportedHost,
    string ApiAssemblyVersion,
    string ApiAssemblyPath,
    string ModelPath,
    string ExpectedDurableModelPath,
    string PresentUnits,
    bool ModelLocked,
    int FrameCount,
    int SelectedObjectCount,
    IReadOnlyList<FrameSelection> SelectedFrames,
    IReadOnlyList<string> Diagnostics
)
{
    public bool Complete => Diagnostics.Count == 0 && SelectedFrames.All(frame => frame.Complete);
}

internal sealed record SelectionExportDocument
{
    [JsonPropertyName("schema")]
    public string Schema { get; init; } = "etabs-beam-generator/plugin-selection@1";

    [JsonPropertyName("generated_at")]
    public DateTimeOffset GeneratedAt { get; init; }

    [JsonPropertyName("complete")]
    public bool Complete { get; init; }

    [JsonPropertyName("plugin_version")]
    public string PluginVersion { get; init; } = "";

    [JsonPropertyName("process_id")]
    public int ProcessId { get; init; }

    [JsonPropertyName("host_version")]
    public string HostVersion { get; init; } = "";

    [JsonPropertyName("api_assembly_version")]
    public string ApiAssemblyVersion { get; init; } = "";

    [JsonPropertyName("model_path")]
    public string ModelPath { get; init; } = "";

    [JsonPropertyName("expected_durable_model_path")]
    public string ExpectedDurableModelPath { get; init; } = "";

    [JsonPropertyName("present_units")]
    public string PresentUnits { get; init; } = "";

    [JsonPropertyName("model_locked")]
    public bool ModelLocked { get; init; }

    [JsonPropertyName("frame_count")]
    public int FrameCount { get; init; }

    [JsonPropertyName("selected_object_count")]
    public int SelectedObjectCount { get; init; }

    [JsonPropertyName("selected_frames")]
    public IReadOnlyList<FrameSelection> SelectedFrames { get; init; } = Array.Empty<FrameSelection>();

    [JsonPropertyName("diagnostics")]
    public IReadOnlyList<string> Diagnostics { get; init; } = Array.Empty<string>();
}

internal sealed class PluginSettings
{
    public int SchemaVersion { get; set; }

    public string ConfigPath { get; set; } = "";

    public string OutputRoot { get; set; } = "";

    public string SelectionMode { get; set; } = "selected";

    public bool ExportExcel { get; set; }

    /// <summary>Optional ETABS API DLL override. Empty means use the host assembly path.</summary>
    public string EtabsApiPath { get; set; } = "";

    public bool ExportRebarWorkbook { get; set; }

    public bool ExportBeamResultDxf { get; set; }

    public int DxfTextHeight { get; set; } = DxfTextHeights.Default;

    public string DetailingPolicy { get; set; } = DetailingPolicyIds.Default;

    public string TopRebarFactorText { get; set; } = RebarDemandFactors.DefaultTopText;

    public string BottomRebarFactorText { get; set; } = RebarDemandFactors.DefaultBottomText;

    public string StirrupFactorText { get; set; } = RebarDemandFactors.DefaultStirrupText;
}

internal static class DxfTextHeights
{
    public const int Default = 100;
    public static readonly int[] Options = { 25, 50, 75, 100, 125, 150, 200, 250, 300 };
}

internal static class RebarDemandFactors
{
    public const string DefaultTopText = "1.05";
    public const string DefaultBottomText = "1.15";
    public const string DefaultStirrupText = "1.10";

    public const decimal DefaultTop = 1.05m;
    public const decimal DefaultBottom = 1.15m;
    public const decimal DefaultStirrup = 1.10m;

    public static bool TryParse(string? text, out decimal value) =>
        decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
        && value >= 1m;

    public static string ToInvariantString(decimal value) => value.ToString(CultureInfo.InvariantCulture);
}

internal static class DetailingPolicyIds
{
    public const string Legacy = "legacy";
    public const string Drawing20260924V1 = "drawing_20260924_v1";
    public const string DrawingV3 = "drawing_v3";
    public const string Default = DrawingV3;

    public static bool IsValid(string? value) =>
        value is Legacy or Drawing20260924V1 or DrawingV3;
}

internal sealed record DetailingPolicyOption(string Id, string Label)
{
    public override string ToString() => Label;
}

internal sealed record WorkflowRunRequest(
    string RunnerExecutable,
    string WorkingDirectory,
    string ConfigPath,
    string EtabsApiPath,
    string OutputDirectory,
    string SelectionMode,
    bool ExportExcel,
    bool ExportRebarWorkbook,
    int EtabsProcessId,
    string ExpectedModelPath,
    bool TowerCheck = false,
    bool TowerPreflightOnly = false,
    bool TowerContinueOnReview = false,
    bool TowerCreateGroups = false,
    string TowerPlanPath = "",
    bool ExportBeamResultDxf = false,
    int DxfTextHeight = DxfTextHeights.Default,
    string DetailingPolicy = DetailingPolicyIds.Default,
    decimal TopRebarFactor = RebarDemandFactors.DefaultTop,
    decimal BottomRebarFactor = RebarDemandFactors.DefaultBottom,
    decimal StirrupFactor = RebarDemandFactors.DefaultStirrup
);
