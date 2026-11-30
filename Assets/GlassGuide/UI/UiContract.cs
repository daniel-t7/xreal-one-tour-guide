using System;

namespace GlassGuide.UI
{
    public enum UiScreen
    {
        Connecting,
        LandmarkPicker,
        Navigation,
        Settings,
        Diagnostics
    }

    public enum UiDeviceMode
    {
        Phone,
        Glasses
    }

    public enum UiStepState
    {
        Pending,
        Active,
        Done,
        Failed,
        Skipped
    }

    public enum UiAction
    {
        OpenPlaces,
        OpenSettings,
        OpenDiagnostics,
        CloseOverlay,
        SelectLandmark,
        RetryLandmarks,
        UseTenKmRadius,
        UseTestData,
        RetryStartup,
        OpenAppSettings,
        SetMode,
        ToggleUnits,
        CycleTextSize,
        ToggleMute,
        TestVoice,
        ReplayNarration,
        CycleRadius,
        ToggleMotion,
        CycleArrowSize,
        SetUnits,
        SetTextSize,
        SetArrowSize,
        SetRadius,
        SetInfoDetail,
        Redetect,
        CalibrateNorth,
        CopyReport
    }

    public readonly struct UiCommand
    {
        public readonly UiAction Action;
        public readonly int Index;
        public readonly float Value;

        public UiCommand(UiAction action, int index = 0, float value = 0f)
        {
            Action = action;
            Index = index;
            Value = value;
        }
    }

    public readonly struct UiStep
    {
        public readonly string Label;
        public readonly string Detail;
        public readonly UiStepState State;
        public readonly float ElapsedSeconds;

        public UiStep(string label, string detail, UiStepState state, float elapsedSeconds)
        {
            Label = label;
            Detail = detail;
            State = state;
            ElapsedSeconds = elapsedSeconds;
        }
    }

    public readonly struct UiLandmark
    {
        public readonly int Index;
        public readonly string Title;
        public readonly string Distance;
        public readonly string Description;

        public UiLandmark(int index, string title, string distance, string description)
        {
            Index = index;
            Title = title;
            Distance = distance;
            Description = description;
        }
    }

    public sealed class UiState
    {
        public UiScreen Screen;
        public UiDeviceMode Mode;
        public bool IsEditor;
        public int Revision;

        public string City = string.Empty;
        public string Quality = string.Empty;
        public string Status = string.Empty;
        public string Failure = string.Empty;
        public bool StartupFailed;
        public bool HasFix;
        public bool HasGps;
        public bool GpsCheckComplete;
        public bool CanUseTestData;
        public bool IsDemoData;
        public float ElapsedSeconds;

        public UiStep[] Steps = Array.Empty<UiStep>();
        public UiLandmark[] Landmarks = Array.Empty<UiLandmark>();
        public string LandmarkError = string.Empty;
        public int LandmarkCount;

        public string Destination = string.Empty;
        public string Distance = string.Empty;
        public string InfoLine = string.Empty;
        public float BearingDegrees;
        public float HeadingDegrees;
        public bool HasHeading;
        public bool HasDestination;
        public bool AtDestination;
        public float ProgressToDestination;
        public bool AudioSpeaking;
        public string NavigationInstruction = string.Empty;
        public string FactSummary = string.Empty;
        public float[] MapPoints = Array.Empty<float>();

        public string ModeName = "Auto";
        public int ModeIndex;
        public bool UnitsKm = true;
        public float TextSize = 20f;
        public bool MuteAudio;
        public bool ReduceMotion;
        public float ArrowSize = 1f;
        public float SearchRadiusKm = 5f;
        public bool CompassAvailable;
        public float HeadingAccuracy;
        public bool NorthCalibrated;
        public bool IsMock;

        public string Fingerprint = string.Empty;
        public string Permissions = string.Empty;
        public string Provider = string.Empty;
        public string LastError = string.Empty;
        public string LogReport = string.Empty;
    }

    /// <summary>The single boundary between game logic and every UI target.</summary>
    public interface IGlassGuideView : IDisposable
    {
        event Action<UiCommand> CommandRaised;

        void Initialize(UiDeviceMode mode);

        void Render(UiState state);

        void ShowToast(string message);
    }
}
