using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using AuroraRgb.Modules;
using AuroraRgb.Modules.Inputs;
using AuroraRgb.Settings;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace AuroraRgb.Controls;

/// <summary>
/// Interaction logic for Control_Keybind.xaml
/// </summary>
public partial class Control_Keybind
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Content)]
    public static readonly DependencyProperty KeybindProperty = DependencyProperty.Register(
        "Keybind", typeof(Keybind), typeof(Control_Keybind));

    public Keybind? ContextKeybind
    {
        get => (Keybind)GetValue(KeybindProperty);
        set
        {
            SetValue(KeybindProperty, value);

            if (value == null) return;
            textBoxKeybind.Text = value.ToString();
            KeybindUpdated?.Invoke(this, value);
        }
    }

    public delegate void NewKeybindArgs(object? sender, Keybind newKeybind);

    public event NewKeybindArgs? KeybindUpdated;

    public static Control_Keybind? _ActiveKeybind { get; private set; } //Makes sure that only one keybind can be set at a time

    public Control_Keybind()
    {
        InitializeComponent();
    }

    private void InputEventsKeyDown(object? sender, KeyboardKeyEventArgs e)
    {
        var session = _recordingSession;
        if (session == null || !session.AcceptingInput) return;

        Dispatcher.BeginInvoke(() =>
            {
                if (!ReferenceEquals(_recordingSession, session) || !ReferenceEquals(_ActiveKeybind, this)) return;
                var pressedKeys = e.PressedKeys;

                if (ContextKeybind != null)
                {
                    ContextKeybind.SetKeys(pressedKeys);
                    textBoxKeybind.Text = ContextKeybind.ToString();
                    KeybindUpdated?.Invoke(this, ContextKeybind);
                }
                else
                    textBoxKeybind.Text = "ERROR (No KeybindProperty set)";
            }, DispatcherPriority.Input);
    }

    private sealed class RecordingSession
    {
        public volatile bool AcceptingInput = true;
    }

    private volatile RecordingSession? _recordingSession;
    private bool _isRecording;
    public void Start()
    {
        if (_ActiveKeybind != null)
            _ActiveKeybind.Stop();

        _recordingSession = new RecordingSession();
        _isRecording = true;
        _ActiveKeybind = this;

        buttonToggleAssign.Content = "Stop";
    }

    public void Stop()
    {
        _recordingSession = null;
        buttonToggleAssign.Content = "Assign";
        _isRecording = false;
        if (ReferenceEquals(_ActiveKeybind, this))
            _ActiveKeybind = null;
        KeybindUpdated?.Invoke(this, ContextKeybind);
    }

    private void buttonToggleAssign_Click(object? sender, RoutedEventArgs e)
    {
        if (_isRecording)
            Stop();
        else
            Start();
    }

    private void Grid_LostFocus(object? sender, RoutedEventArgs e)
    {
        var session = _recordingSession;
        if (session == null || !ReferenceEquals(_ActiveKeybind, this)) return;

        // Reject new input immediately, but let already queued key events finish
        // before ending the recording. Tab and shell shortcuts can move focus.
        session.AcceptingInput = false;
        Dispatcher.BeginInvoke(() =>
        {
            if (ReferenceEquals(_recordingSession, session))
                Stop();
        }, DispatcherPriority.Input);
    }

    private void Grid_KeyDown(object? sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (_isRecording && key is Key.Down or Key.Up or Key.Left or Key.Right or Key.Tab)
            e.Handled = true;
    }

    private async void Control_Keybind_OnLoaded(object sender, RoutedEventArgs e)
    {
        (await InputsModule.InputEvents).KeyDown -= InputEventsKeyDown;
        (await InputsModule.InputEvents).KeyDown += InputEventsKeyDown;
    }

    private async void Control_Keybind_OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (ReferenceEquals(_ActiveKeybind, this))
            Stop();
        (await InputsModule.InputEvents).KeyDown -= InputEventsKeyDown;
    }
}