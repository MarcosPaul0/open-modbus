using System.Globalization;
using OpenModbus.Application.Alerts;
using OpenModbus.Application.Notifications;
using OpenModbus.Application.Reading;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Localization;

internal sealed class EnglishTexts : Texts
{
    public override string Connections => "Connections";
    public override string Language => "Language";
    public override string OpenWindow => "Open";
    public override string Exit => "Exit";
    public override string GoesOnInTray => "OpenModbus is still running";
    public override string GoesOnInTrayHint => "It stays in the system tray, reading and notifying. To end it, choose Exit in the menu of its icon";
    public override string OtherInstanceSilent => "OpenModbus is already running, but it does not answer. End it and try again";
    public override string OpenLogFolder => "Open log folder";
    public override string LogFolderHint => "Drops of the connection, refused variables and other errors, without the values read";
    public override string Version(string number) => $"Version {number}";
    public override string FolderNotOpened(string path) => $"The folder could not be opened. It is at {path}";
    public override string StartWithSystem => "Start with the system";
    public override string StartWithSystemHint => "OpenModbus starts in the tray when you sign in, and goes on with the connection that was open";
    public override string SystemStartNotChanged(bool isEnabled) => isEnabled
        ? "Could not turn on the start with the system: the system refused it"
        : "Could not turn off the start with the system: the system refused it";
    public override string SendTestNotification => "Send test notification";
    public override string SendTestNotificationHint => "Shows whether the alerts can call you through this system";
    public override string TestNotification => "Test notification";
    public override string TestNotificationHint => "The alerts of OpenModbus will appear like this";
    public override string NotificationAccepted => "The system accepted the notification. If it did not appear, look at the notification settings of the system";
    public override string NotificationNotSent(NotificationFailure failure) => failure switch
    {
        NotificationFailure.Unavailable => "The notification was not sent: this system has no notification service now",
        NotificationFailure.Refused => "The notification was not sent: the system refused it",
        NotificationFailure.NoAnswer => "The notification was not sent: the system did not answer in time",
        _ => throw new ArgumentOutOfRangeException(nameof(failure)),
    };
    public override string NotificationsMissing => "Notifications are not reaching you. What triggers still goes to the list below";
    public override string Settings => "Settings";
    public override string Host => "Host";
    public override string Port => "Port";
    public override string UnitId => "Unit ID";
    public override string ConnectionType => "Type";
    public override string Tcp => "TCP";
    public override string Rtu => "RTU";
    public override string SerialPort => "Serial port";
    public override string SerialPortRequired => "Enter the name of a serial port";
    public override string NoSerialPort => "No serial port was found. Connect the adapter, or type the name.";
    public override string Speed => "Speed (bps)";
    public override string Parity => "Parity";

    public override string ParityName(SerialParity parity) => parity switch
    {
        SerialParity.Even => "Even",
        SerialParity.Odd => "Odd",
        SerialParity.None => "None",
        _ => throw new ArgumentOutOfRangeException(nameof(parity)),
    };

    public override string DataBits => "Data bits";
    public override string StopBits => "Stop bits";
    public override string Timeout => "Timeout (ms)";
    public override string Connected => "Connected";
    public override string Reconnecting => "Reconnecting";
    public override string Disconnect => "Disconnect";
    public override string Connect => "Connect";
    public override string BackToConnections => "← Connections";
    public override string DisconnectTitle => "Disconnect?";
    public override string DisconnectWarning(string connection) => $"\"{connection}\" will be disconnected.";
    public override string NotConnected(string connection, string reason) => $"\"{connection}\" was not connected. {reason}.";
    public override string Test => "Test connection";
    public override string TestSucceeded => "Connection successful";
    public override string TestFailed(string cause) => $"The connection test failed. {cause}";
    public override string TestNoAnswer(int unit, int milliseconds) => $"Connected, but Unit ID {unit} did not answer within {milliseconds} ms";
    public override string HostRequired => "Enter a name or an IP address";
    public override string AcceptedRange(int min, int max) => $"From {min} to {max}";

    public override string ConnectionName => "Name";
    public override string NewConnection => "New connection";
    public override string NoConnectionSaved => "No connection was saved yet";
    public override string Save => "Save";
    public override string ConnectionSaved => "Connection saved";
    public override string Discard => "Discard";
    public override string DiscardTitle => "Discard the changes?";
    public override string DiscardWarning => "What you typed was not saved.";
    public override string KeepEditing => "Keep editing";
    public override string EditConnection => "Edit connection";
    public override string Edit => "Edit";
    public override string StopTest => "Stop test";
    public override string MoreActions => "More actions";
    public override string Duplicate => "Duplicate";
    public override string Remove => "Remove";
    public override string CopyMarker => " (copy)";
    public override string RemoveWarning => "This cannot be undone.";
    protected override string VariablesRemoved(int count) => count == 1 ? "1 variable will be removed too." : $"{count} variables will be removed too.";
    public override string RemoveTitle(string connection) => $"Remove \"{connection}\"?";
    public override string ConfigurationNewer => "A newer version of the application saved this file";
    public override string AccessDenied => "The operating system refused access to the file";
    public override string CannotOpenFile => "The file could not be opened";
    public override string DiskFull => "The disk is full";
    public override string FileInUse => "Another program is using the file";
    public override string ChangedElsewhere => "Another window changed this connection";
    public override string FileDamaged => "The file is damaged";
    public override string FileFailed => "The file could not be read or written";
    public override string NotSaved(string reason) => $"Not saved. {reason}.";
    public override string ConfigurationDamaged(string copy) => $"The saved configuration was damaged, so the application opened without it. A copy is in {copy}";
    public override string ConfigurationBlocked(string reason) => $"The saved configuration cannot be used. {reason}. It was left as it is, and nothing can be saved until the application opens again.";
    public override string Export => "Export…";
    public override string ExportAll => "Export all…";
    public override string Import => "Import…";
    public override string NoFilePicker => "The system could not offer a file of this computer";
    public override string NotAProfileFile => "This is not a file of OpenModbus connections";
    public override string ProfileFileNewer => "A newer version of the application exported this file";
    public override string ProfileFileEmpty => "The file has no connection";
    public override string NotExported(string reason) => $"Not exported. {reason}.";
    public override string NotImported(string reason) => $"Nothing was imported. {reason}.";
    public override string ProfilesExported(int count) => $"Connections exported: {count}";
    public override string ProfilesImported(int count) => $"Connections imported: {count}";
    public override string InvalidProfile(int position, string? name) => name is null ? $"Connection {position} of the file is invalid" : $"Connection {position} of the file, \"{name}\", is invalid";
    public override string NameInUse => "Another connection has this name";
    public override string NameLength(int max) => $"From 1 to {max} characters";

    public override string Variables => "Variables";
    public override string NewVariable => "New variable";
    public override string EditVariable => "Edit variable";
    public override string OptionalDescription => "Description (optional)";
    public override string ObserveAfterSaving => "Observe this variable";
    public override string VariableSaved => "Variable saved";
    public override string NoVariableTitle => "Nothing is being observed yet";
    public override string NoVariableText(int milliseconds) => $"A variable gives a name to an address of the device and shows its value here, updated {(milliseconds == 1000 ? "every second" : $"every {milliseconds} ms")}.";
    public override string Interval => "Read interval (ms)";
    public override string IntervalHint => "For every variable without an interval of its own";
    public override string OptionalInterval => "Read interval (ms, optional)";
    public override string BlankInterval(int milliseconds) => $"Blank uses the one of the connection: {milliseconds} ms";
    public override string BlankOrRange(int min, int max) => $"Blank, or from {min} to {max}";
    public override string EveryInterval(int milliseconds) => $"Every {milliseconds} ms";
    public override string EveryIntervalOfConnection(int milliseconds) => $"Every {milliseconds} ms (connection)";
    public override string Advanced => "Advanced";
    public override string GroupNeighbors => "Read neighboring variables together";
    public override string LargestGap => "Largest gap (addresses)";
    public override string LargestGapHint => "Unused addresses read to join two variables";
    public override string MaxRegisters => "Registers per request";
    public override string MaxBits => "Bits per request";
    public override string VariableTooLarge(string variable, int registers) => $"The variable \"{variable}\" has {registers} registers";
    public override string LargerThanLimit(int registers, int limit) => $"It has {registers} registers, and the limit of the connection is {limit}";
    public override string PickFromReading => "Look for addresses in a one-off reading";
    public override string WaitingForValue => "Waiting for the first value…";
    public override string OutOfDate => "Out of date";
    public override string LastValueAt(string time) => $"Last value at {time}";
    public override string Paused => "Paused";
    public override string Pause => "Pause";
    public override string Resume => "Resume";
    public override string PauseAll => "Pause all";
    public override string ResumeAll => "Resume all";
    public override string SearchVariables => "Search by name, description or address";
    public override string ShowVariables => "Variables to show";
    public override string StateFilter(VariableState state) => state switch
    {
        VariableState.Observed => "Observed",
        VariableState.WithProblem => "With a problem",
        VariableState.Paused => "Paused",
        _ => "All",
    };
    public override string ShownOf(int shown, int all) => $"{shown} of {all}";
    public override string NoMatchTitle => "No variable to show";
    public override string NoMatchText => "No variable matches the search and the selected state.";
    public override string ClearFilter => "Clear filter";
    public override string SortedHeader(string header, bool isDescending) => $"{header}, {(isDescending ? "descending order" : "ascending order")}";
    protected override string DateFormat => "MM/dd/yyyy";
    public override string Reconnect => "Reconnect";
    public override string NotReconnected(string reason) => $"Could not reconnect. {reason}.";
    public override string NextAttempt(int attempt, int seconds) => $"Attempt {attempt} in {seconds} s";
    public override string RunningAttempt(int attempt) => $"Attempt {attempt}: waiting for the server…";
    public override string Dropped(string reason) => $"The connection was closed. {reason}.";
    public override string DroppedBy(string variable, string reason) => $"The connection dropped while \"{variable}\" was being read. {reason}.";
    public override string DroppedByGroup(string addresses, string reason) => $"The connection dropped while {addresses} were being read. {reason}.";
    public override string ReadSummary(int variables, int requests) => $"{variables} {(variables == 1 ? "variable" : "variables")} in {requests} {(requests == 1 ? "request" : "requests")}";
    public override string Load(EstimatedLoad load) => load.Share < 0.01m ? "load below 1%" : $"load {load.Percent}%";
    public override string? LoadWarning(LoadLevel level) => level switch
    {
        LoadLevel.MayBeLate => "Readings may be late: the device is busy almost all the time.",
        LoadLevel.Impossible => "The device cannot meet the intervals. Make them longer or pause variables.",
        _ => null,
    };
    protected override string AddressesOf(string area, int first, int last) => first == last ? $"{area} {first}" : $"{area} {first} to {last}";
    public override string NotObserved => "Not observed";
    public override string Observed => "Observed";
    public override string Observe => "Observe";

    public override string Alerts => "Alerts";
    public override string NewAlert => "New alert";
    public override string EditAlert => "Edit alert";
    public override string AlertSaved => "Alert saved";
    public override string AlertNameInUse => "Another alert of this connection has this name";
    public override string NoAlertTitle => "No alert yet";
    public override string NoAlertText => "An alert watches the observed variables and tells you when what you described happens.";
    public override string NoComparableVariable => "This connection has no variable that can be compared yet. Create one in Variables.";
    public override string SessionTitle => "Triggered in this session";
    public override string NoEventText => "The alerts that trigger while the application is open appear here. The list starts empty each time it opens.";
    public override string ClearSession => "Clear";
    public override string AlertsNotSeen(string count) => $"Alerts, {count} not seen";
    public override string VariableLabel => "Variable";
    public override string VariableRequired => "Choose a variable";
    public override string ComparisonLabel => "Condition";
    public override string NoCurrentValue => "no current value";
    protected override string ConditionMet => "met";
    protected override string ConditionNotMet => "not met";
    protected override string ConditionUnknown => "no earlier value";
    public override string ComparisonName(ComparisonKind kind) => kind switch
    {
        ComparisonKind.ChangesToTrue => "Changes to true",
        ComparisonKind.ChangesToFalse => "Changes to false",
        ComparisonKind.AnyChange => "Any change",
        ComparisonKind.Greater => "Greater than",
        ComparisonKind.Less => "Less than",
        ComparisonKind.Equal => "Equal to",
        ComparisonKind.Inside => "Inside the range",
        ComparisonKind.Outside => "Outside the range",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public override string AddCondition => "Add condition";
    public override string AddGroup => "Add group";
    public override string RemoveCondition => "Remove condition";
    public override string AnyChangeHint => "An alert on any change has a single condition.";
    public override string GroupLabel => "How the conditions of this group are joined";
    public override string GroupsLabel => "How the groups are joined";
    public override string JoiningName(Joining joining) => joining == Joining.All ? "AND: all must be true" : "OR: one is enough";
    public override string UpperLimit => "To";
    public override string Hysteresis => "Hysteresis";
    public override string HysteresisHint => "How far the value must go back before the condition ends";
    public override string LimitAccepted => "A number up to 1E+27, with up to 10 decimals";
    public override string LimitsReversed => "It must be greater than the lower limit";
    public override string HysteresisAccepted => "0 or a positive number, with up to 10 decimals";
    public override string HysteresisOutside => "At most half of the distance between the limits, or the condition would never end";
    public override string TimeInCondition => "Time in the condition (s)";
    public override string TimeInConditionHint => "The alert triggers only after being true for this long";
    public override string TimeBetween => "Time between notifications (s)";
    public override string TimeBetweenHint => "A trigger within this time is only listed";
    public override string AlertStateName(AlertState state) => state switch
    {
        AlertState.Disabled => "Disabled",
        AlertState.Waiting => "Waiting",
        AlertState.Normal => "Normal",
        AlertState.Active => "Active",
        _ => throw new ArgumentOutOfRangeException(nameof(state)),
    };

    public override string SilenceAlert => "Silence";
    public override string SilenceFifteenMinutes => "For 15 minutes";
    public override string SilenceOneHour => "For 1 hour";
    public override string SilenceEightHours => "For 8 hours";
    public override string SilenceOneDay => "For 24 hours";
    public override string EndSilence => "End silence";
    public override string SilencedUntil(string moment) => $"Silenced until {moment}";
    public override string Enable => "Enable";
    public override string Disable => "Disable";
    protected override string Reason(Unavailability reason) => reason switch
    {
        Unavailability.NotObserved => "not observed",
        Unavailability.Paused => "paused",
        Unavailability.Waiting => "waiting for the first value",
        Unavailability.OutOfDate => "out of date",
        Unavailability.Refused => "the device answers with an exception",
        _ => throw new ArgumentOutOfRangeException(nameof(reason)),
    };

    protected override string InAlerts(string names) => $"In alerts: {names}";
    protected override string ActiveAlerts(string names) => $"Active: {names}";

    public override string CommunicationLost => "Communication lost";
    public override string CommunicationRestored => "Communication restored";
    public override string OtherAlerts(int count) => $"{count} other alerts triggered";
    public override string OtherAlertsHint => "See them in Alerts";
    protected override string AndMore(int count) => $"and {count} more";
    protected override string AtTime(string fact, string time) => $"{fact} at {time}";
    public override string CommunicationAlert => "Communication";
    public override string EditCommunicationAlert => "Edit communication alert";
    public override string NewsLabel => "What to tell";
    public override string NewsName(CommunicationNews news) => news switch
    {
        CommunicationNews.Both => "Loss and return",
        CommunicationNews.Loss => "Only the loss",
        CommunicationNews.Return => "Only the return",
        _ => throw new ArgumentOutOfRangeException(nameof(news)),
    };

    public override string TimeGone => "Time without communication (s)";
    public override string TimeGoneHint => "A loss that ends before this is not told";
    public override string Answering => "The device answers again";
    protected override string GoneFor(string time) => $"Without communication for {time}";
    public override string? NotDelivered(Delivery delivery) => delivery switch
    {
        Delivery.Notified => null,
        Delivery.Silenced => "Silenced",
        Delivery.TooSoon => "Not notified",
        _ => throw new ArgumentOutOfRangeException(nameof(delivery)),
    };

    public override string ComparedAsShown(int decimals) => decimals == 1 ? "Compared with 1 decimal, as it is shown" : $"Compared with {decimals} decimals, as it is shown";
    protected override string LimitLabel(bool isRange) => isRange ? "From" : "Value";
    protected override string Range(string low, string high) => $"{low} to {high}";
    protected override string UsedByAlerts(string alerts) => $"Compared by {alerts}. Change or remove the alert first";
    protected override string AlertsRemoved(int count) => count == 1 ? "1 alert that uses it will be removed too." : $"{count} alerts that use it will be removed too.";
    protected override string And => "AND";
    protected override string Or => "OR";

    protected override string ObservedAs(string variables) => $"Already observed: {variables}. Click to see it";
    public override string VariableExists(string variable) => $"\"{variable}\" already reads this address in the same way";
    public override string VariableNameInUse => "Another variable of this connection has this name";
    public override string TextLength(int max) => $"Up to {max} characters";
    public override NumberFormatInfo Numbers { get; } = new() { NumberDecimalSeparator = "." };
    public override string TestReading => "Test reading";
    public override string TestResult => "Value read";
    public override string CannotTest => "No connection to test with";
    public override string InterpretationLabel => "Interpretation";
    public override string Scale => "Scale";
    public override string ScaleAccepted => "From -1,000,000,000 to 1,000,000,000, with up to 10 decimals, and not 0";
    public override string Offset => "Offset";
    public override string OffsetAccepted => "From -1,000,000,000 to 1,000,000,000, with up to 10 decimals";
    public override string Unit => "Unit (optional)";
    public override string Decimals => "Decimals (optional)";
    public override string AsciiText => "ASCII text";
    public override string SingleBit => "Single bit";
    public override string OrderLabel => "Order of bytes and words";
    public override string Registers => "Registers";
    public override string RegistersHint => "2 characters in each";
    public override string SwapsBytes => "Swap the two bytes of each register";
    public override string BitHint => "0 is the least significant";
    public override string StateHint => "It is read as 0 or 1, with no interpretation.";
    public override string TextOfRegisters(int registers) => $"text, {registers} reg.";
    protected override string UnsignedInteger(int bits) => $"Unsigned integer, {bits} bits";
    protected override string SignedInteger(int bits) => $"Signed integer, {bits} bits";
    protected override string FloatingPoint(int bits) => $"Floating point, {bits} bits";
    public override string OrderDetail(RegisterOrder order) => order switch
    {
        RegisterOrder.Abcd => "As received",
        RegisterOrder.Cdab => "Words reversed",
        RegisterOrder.Badc => "Bytes swapped",
        RegisterOrder.Dcba => "Words and bytes",
        _ => throw new ArgumentOutOfRangeException(nameof(order)),
    };

    public override string Reading => "One-off reading";
    public override string Area => "Data type";
    public override string Coils => "Coils (FC01)";
    public override string DiscreteInputs => "Discrete inputs (FC02)";
    public override string HoldingRegisters => "Holding registers (FC03)";
    public override string InputRegisters => "Input registers (FC04)";
    public override string Address => "Address";
    public override string AddressBase => "Address base";
    public override string BaseZero => "Base 0";
    public override string BaseOne => "Base 1";
    public override string WillSendAddress(int address) => $"Sent: {address}";
    public override string Quantity => "Quantity";
    public override string Read => "Read";
    public override string Cancel => "Cancel";
    public override string Running => "Waiting for the device…";
    public override string Updating(int milliseconds) => $"Updating every {milliseconds} ms";
    public override string Stop => "Stop";
    public override string ReadingPaused => "Paused. These are the last values read.";
    public override string NothingRead => "Nothing was read yet";

    public override string SentAddress => "Sent address";
    public override string Value => "Value";
    public override string Unsigned => "Unsigned";
    public override string Signed => "Signed";
    public override string Hexadecimal => "Hex";
    public override string Bits => "Bits";
    public override string HostNotFound => "Host not found";
    public override string Refused => "The server refused the connection";
    public override string NetworkUnreachable => "The network or the server is unreachable";
    public override string ConnectTimeout(int milliseconds) => $"The connection did not open within {milliseconds} ms";
    public override string ResponseTimeout(int milliseconds) => $"The device did not answer within {milliseconds} ms";
    public override string ClosedByServer => "The server closed the connection";
    public override string MalformedResponse => "The response of the device is malformed";
    public override string DeviceUnreachable => "The gateway did not reach the device";
    public override string PortNotFound(string port) => $"The serial port {port} does not exist";
    public override string PortInUse(string port) => $"The serial port {port} is in use by another program";
    public override string PortDenied(string port) => $"There is no permission to use the serial port {port}";
    public override string PortLost(string port) => $"The serial port {port} disappeared";
    protected override string PortGroup => "On Linux, your user must belong to the group that owns the port";
    public override string Cancelled => "Cancelled";
    public override string ConnectionFailed => "The connection failed";

    public override string DeviceException(byte code) => $"Exception {code:X2}: {ExceptionName(code)}";

    private static string ExceptionName(byte code) => code switch
    {
        0x01 => "Illegal function",
        0x02 => "Illegal data address",
        0x03 => "Illegal data value",
        0x04 => "Server device failure",
        0x05 => "Acknowledge",
        0x06 => "Server device busy",
        0x08 => "Memory parity error",
        0x0A => "Gateway path unavailable",
        0x0B => "Gateway target device failed to respond",
        _ => "Unknown exception",
    };
}
