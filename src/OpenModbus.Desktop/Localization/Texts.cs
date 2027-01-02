using System.Globalization;
using OpenModbus.Application.Alerts;
using OpenModbus.Application.Configuration;
using OpenModbus.Application.Connections;
using OpenModbus.Application.Notifications;
using OpenModbus.Application.Reading;
using OpenModbus.Domain.Alerts;
using OpenModbus.Domain.Connections;
using OpenModbus.Domain.Reading;
using OpenModbus.Domain.Variables;

namespace OpenModbus.Desktop.Localization;

/// <summary>Every text of the interface. A language that misses one does not compile.</summary>
internal abstract class Texts
{
    // A notification has little room.
    private const int MostNamed = 3;

    public abstract string Connections { get; }
    public abstract string Language { get; }
    /// <summary>In the tray, where it brings the window back.</summary>
    public abstract string OpenWindow { get; }
    public abstract string Exit { get; }
    public abstract string GoesOnInTray { get; }
    public abstract string GoesOnInTrayHint { get; }

    /// <summary>In the error output, when the application was started again.</summary>
    public abstract string OtherInstanceSilent { get; }
    public abstract string OpenLogFolder { get; }
    public abstract string LogFolderHint { get; }
    public abstract string Version(string number);
    public abstract string FolderNotOpened(string path);
    public abstract string StartWithSystem { get; }
    public abstract string StartWithSystemHint { get; }
    public abstract string SystemStartNotChanged(bool isEnabled);
    public abstract string SendTestNotification { get; }
    public abstract string SendTestNotificationHint { get; }
    public abstract string TestNotification { get; }
    public abstract string TestNotificationHint { get; }
    public abstract string NotificationAccepted { get; }
    public abstract string NotificationNotSent(NotificationFailure failure);

    /// <summary>What the alerts show while the notifications fail.</summary>
    public abstract string NotificationsMissing { get; }
    public abstract string Settings { get; }
    public abstract string Host { get; }
    public abstract string Port { get; }
    public abstract string UnitId { get; }
    public abstract string ConnectionType { get; }
    public abstract string Tcp { get; }
    public abstract string Rtu { get; }
    public abstract string SerialPort { get; }
    public abstract string SerialPortRequired { get; }
    public abstract string NoSerialPort { get; }
    public abstract string Speed { get; }
    public abstract string Parity { get; }
    public abstract string ParityName(SerialParity parity);
    public abstract string DataBits { get; }
    public abstract string StopBits { get; }
    public abstract string Timeout { get; }
    public abstract string Connected { get; }
    public abstract string Reconnecting { get; }
    public abstract string Disconnect { get; }
    public abstract string Connect { get; }
    public abstract string BackToConnections { get; }
    public abstract string DisconnectTitle { get; }
    public abstract string DisconnectWarning(string connection);
    public abstract string NotConnected(string connection, string reason);

    /// <summary>Where the device is, and its Unit ID. The brackets tell an IPv6 address from its port.</summary>
    public string Server(ConnectionSettings settings) => $"{AddressOf(settings)} · {UnitId} {settings.Unit.Value}";

    private static string AddressOf(ConnectionSettings settings) => settings switch
    {
        TcpSettings { Endpoint: var (host, port) } => $"{(host.Value.Contains(':') ? $"[{host.Value}]" : host.Value)}:{port.Value}",
        RtuSettings { Line: var line } => $"{line.Port.Value} · {line.Speed.Value} {line.Format}",
        _ => throw new ArgumentOutOfRangeException(nameof(settings)),
    };

    public abstract string Test { get; }
    public abstract string TestSucceeded { get; }
    public abstract string TestFailed(string cause);
    public abstract string TestNoAnswer(int unit, int milliseconds);
    public abstract string HostRequired { get; }
    public abstract string AcceptedRange(int min, int max);

    public abstract string ConnectionName { get; }
    public abstract string NewConnection { get; }
    public abstract string NoConnectionSaved { get; }
    public abstract string Save { get; }
    public abstract string ConnectionSaved { get; }
    public abstract string Discard { get; }
    public abstract string DiscardTitle { get; }
    public abstract string DiscardWarning { get; }
    public abstract string KeepEditing { get; }
    public abstract string EditConnection { get; }
    public abstract string Edit { get; }
    public abstract string StopTest { get; }
    public abstract string MoreActions { get; }
    public abstract string Duplicate { get; }
    public abstract string Remove { get; }
    public abstract string CopyMarker { get; }
    public abstract string RemoveWarning { get; }

    /// <summary>The same warning for a connection, with how many variables go with it.</summary>
    public string RemoveConnectionWarning(int variables) => variables == 0 ? RemoveWarning : $"{VariablesRemoved(variables)} {RemoveWarning}";
    public abstract string RemoveTitle(string connection);
    public abstract string ConfigurationNewer { get; }
    public abstract string AccessDenied { get; }
    public abstract string CannotOpenFile { get; }
    public abstract string DiskFull { get; }
    public abstract string FileInUse { get; }
    public abstract string ChangedElsewhere { get; }
    public abstract string FileDamaged { get; }
    public abstract string FileFailed { get; }
    public abstract string NotSaved(string reason);
    public abstract string ConfigurationDamaged(string copy);
    public abstract string ConfigurationBlocked(string reason);
    public abstract string Export { get; }
    public abstract string ExportAll { get; }
    public abstract string Import { get; }
    public abstract string NoFilePicker { get; }
    public abstract string NotAProfileFile { get; }
    public abstract string ProfileFileNewer { get; }
    public abstract string ProfileFileEmpty { get; }
    public abstract string NotExported(string reason);
    public abstract string NotImported(string reason);
    public abstract string ProfilesExported(int count);
    public abstract string ProfilesImported(int count);
    public abstract string InvalidProfile(int position, string? name);
    public abstract string NameInUse { get; }
    public abstract string NameLength(int max);

    public abstract string Variables { get; }
    public abstract string NewVariable { get; }
    public abstract string EditVariable { get; }
    public abstract string OptionalDescription { get; }
    public abstract string ObserveAfterSaving { get; }
    public abstract string VariableSaved { get; }
    public abstract string NoVariableTitle { get; }
    public abstract string NoVariableText(int milliseconds);
    public abstract string Interval { get; }
    public abstract string IntervalHint { get; }
    public abstract string OptionalInterval { get; }
    public abstract string BlankInterval(int milliseconds);
    public abstract string BlankOrRange(int min, int max);
    public abstract string EveryInterval(int milliseconds);
    public abstract string EveryIntervalOfConnection(int milliseconds);
    public abstract string Advanced { get; }
    public abstract string GroupNeighbors { get; }
    public abstract string LargestGap { get; }
    public abstract string LargestGapHint { get; }
    public abstract string MaxRegisters { get; }
    public abstract string MaxBits { get; }

    /// <summary>A variable that does not fit in the limit typed for its connection.</summary>
    public abstract string VariableTooLarge(string variable, int registers);

    /// <summary>A size that does not fit in the limit of the connection.</summary>
    public abstract string LargerThanLimit(int registers, int limit);
    public abstract string PickFromReading { get; }
    public abstract string WaitingForValue { get; }
    public abstract string OutOfDate { get; }
    public abstract string LastValueAt(string time);
    public abstract string Paused { get; }
    public abstract string Pause { get; }
    public abstract string Resume { get; }
    public abstract string PauseAll { get; }
    public abstract string ResumeAll { get; }
    public abstract string SearchVariables { get; }

    /// <summary>What the selector of states is for.</summary>
    public abstract string ShowVariables { get; }
    public abstract string StateFilter(VariableState state);
    public abstract string ShownOf(int shown, int all);
    public abstract string NoMatchTitle { get; }
    public abstract string NoMatchText { get; }
    public abstract string ClearFilter { get; }

    /// <summary>The header of the column that the table is sorted by.</summary>
    public abstract string SortedHeader(string header, bool isDescending);

    /// <summary>A moment in the zone of the user, with its date when that is not today.</summary>
    public string Moment(DateTimeOffset local, bool isToday) => local.ToString(isToday ? "HH:mm:ss" : $"{DateFormat} HH:mm:ss", CultureInfo.InvariantCulture);

    protected abstract string DateFormat { get; }
    public abstract string Reconnect { get; }
    public abstract string NotReconnected(string reason);
    public abstract string NextAttempt(int attempt, int seconds);
    public abstract string RunningAttempt(int attempt);
    public abstract string Dropped(string reason);
    public abstract string DroppedBy(string variable, string reason);

    /// <param name="addresses">The ones that one request read together.</param>
    public abstract string DroppedByGroup(string addresses, string reason);

    /// <summary>Consecutive addresses as they are sent to the device.</summary>
    public string Addresses(ReadRange range) => AddressesOf(AreaPlural(range.Area), range.Start.Value, range.Start.Value + range.Quantity - 1);

    /// <summary>How many requests read the observed variables.</summary>
    public abstract string ReadSummary(int variables, int requests);

    /// <summary>The part of the time that the device spends on those requests.</summary>
    public abstract string Load(EstimatedLoad load);

    /// <summary>What a high load means for the readings, or null while it is fine.</summary>
    public abstract string? LoadWarning(LoadLevel level);
    public abstract string NotObserved { get; }
    public abstract string Observed { get; }
    public abstract string Observe { get; }

    public abstract string Alerts { get; }
    public abstract string NewAlert { get; }
    public abstract string EditAlert { get; }
    public abstract string AlertSaved { get; }
    public abstract string AlertNameInUse { get; }
    public abstract string NoAlertTitle { get; }
    public abstract string NoAlertText { get; }
    public abstract string NoComparableVariable { get; }

    /// <summary>The heading of what triggered since the application was opened.</summary>
    public abstract string SessionTitle { get; }
    public abstract string NoEventText { get; }
    public abstract string ClearSession { get; }

    /// <summary>How many events were not seen, in the little space of a button.</summary>
    public string Unseen(int count) => count > 99 ? "99+" : $"{count}";
    public abstract string AlertsNotSeen(string count);
    public abstract string VariableLabel { get; }
    public abstract string VariableRequired { get; }
    public abstract string ComparisonLabel { get; }
    public abstract string AddCondition { get; }
    public abstract string AddGroup { get; }
    public abstract string RemoveCondition { get; }
    public abstract string AnyChangeHint { get; }
    public abstract string GroupLabel { get; }
    public abstract string GroupsLabel { get; }
    public abstract string JoiningName(Joining joining);
    public abstract string UpperLimit { get; }
    public abstract string Hysteresis { get; }
    public abstract string HysteresisHint { get; }
    public abstract string LimitAccepted { get; }
    public abstract string LimitsReversed { get; }
    public abstract string HysteresisAccepted { get; }
    public abstract string HysteresisOutside { get; }
    public abstract string TimeInCondition { get; }
    public abstract string TimeInConditionHint { get; }
    public abstract string TimeBetween { get; }
    public abstract string TimeBetweenHint { get; }

    public abstract string AlertStateName(AlertState state);
    public abstract string SilenceAlert { get; }
    public abstract string SilenceFifteenMinutes { get; }
    public abstract string SilenceOneHour { get; }
    public abstract string SilenceEightHours { get; }
    public abstract string SilenceOneDay { get; }
    public abstract string EndSilence { get; }
    public abstract string SilencedUntil(string moment);
    public abstract string Enable { get; }
    public abstract string Disable { get; }
    protected abstract string Reason(Unavailability reason);
    protected abstract string InAlerts(string names);
    protected abstract string ActiveAlerts(string names);

    /// <summary>Why a variable of an alert has nothing to compare.</summary>
    public string Unavailable(UnavailableVariable variable) => $"{variable.Name}: {Reason(variable.Reason)}";

    /// <summary>The alerts of a variable, and which of them are active, if any is.</summary>
    public string InAlerts(string names, string active) => active.Length == 0 ? InAlerts(names) : $"{InAlerts(names)}. {ActiveAlerts(active)}";

    /// <summary>The name of the alert that every connection has.</summary>
    public abstract string CommunicationAlert { get; }
    public abstract string EditCommunicationAlert { get; }
    public abstract string NewsLabel { get; }
    public abstract string NewsName(CommunicationNews news);
    public abstract string TimeGone { get; }
    public abstract string TimeGoneHint { get; }

    /// <summary>The device answers again.</summary>
    public abstract string Answering { get; }
    protected abstract string GoneFor(string time);

    /// <summary>For how long there was no communication.</summary>
    public string GoneFor(TimeSpan time) => GoneFor(Duration(time));

    /// <summary>A time in hours, minutes and seconds, such as "2 min 5 s". The units are the same in every language.</summary>
    private static string Duration(TimeSpan time)
    {
        IEnumerable<(int Count, string Unit)> parts = [((int)time.TotalHours, "h"), (time.Minutes, "min"), (time.Seconds, "s")];
        return time < TimeSpan.FromSeconds(1) ? "0 s" : string.Join(' ', parts.Where(part => part.Count > 0).Select(part => $"{part.Count} {part.Unit}"));
    }

    /// <summary>The titles of the notifications about the communication, whose alert has no name.</summary>
    public abstract string CommunicationLost { get; }
    public abstract string CommunicationRestored { get; }
    public abstract string OtherAlerts(int count);
    public abstract string OtherAlertsHint { get; }
    protected abstract string AndMore(int count);
    protected abstract string AtTime(string fact, string time);

    /// <summary>What happened to a connection and when, in one line of a notification.</summary>
    public string Told(string connection, string fact, DateTimeOffset local) => AtTime($"{connection} · {fact}", Moment(local, isToday: true));

    /// <summary>The value of each variable that made an alert trigger, and how many are left out when there are many.</summary>
    /// <param name="met">The conditions that are true.</param>
    public string ValuesOf(IEnumerable<ConditionSnapshot> met)
    {
        List<string> values = [.. met.DistinctBy(condition => condition.Variable).Select(condition => $"{condition.Variable} = {ValueOf(condition.Value!, condition.Display)}")];
        var named = string.Join(", ", values.Take(MostNamed));
        return values.Count > MostNamed ? $"{named} {AndMore(values.Count - MostNamed)}" : named;
    }

    /// <summary>Why the user was not called when an alert triggered, or null when nothing stood in the way.</summary>
    public abstract string? NotDelivered(Delivery delivery);

    /// <summary>How the number to compare with is rounded.</summary>
    public abstract string ComparedAsShown(int decimals);
    protected abstract string LimitLabel(bool isRange);
    protected abstract string Range(string low, string high);
    protected abstract string UsedByAlerts(string alerts);

    /// <summary>Why a variable cannot have another kind of value.</summary>
    public string UsedByAlerts(IEnumerable<AlertRule> alerts) => UsedByAlerts(string.Join(", ", alerts.Select(alert => $"\"{alert.Name.Value}\"")));

    /// <summary>The label of the only limit, or of the lower one, with the unit of the variable.</summary>
    public string LimitLabel(bool isRange, string? unit) => WithUnit(LimitLabel(isRange), unit, " (", ")");

    /// <summary>A number as the user would type it.</summary>
    public string Typed(decimal number) => number.ToString("0.##########", Numbers);
    public abstract string NoCurrentValue { get; }
    protected abstract string ConditionMet { get; }
    protected abstract string ConditionNotMet { get; }

    /// <summary>A change needs a value from before, which there was not.</summary>
    protected abstract string ConditionUnknown { get; }
    public abstract string ComparisonName(ComparisonKind kind);
    protected abstract string AlertsRemoved(int count);
    protected abstract string And { get; }
    protected abstract string Or { get; }

    /// <summary>The warning before removing a variable, with how many alerts go with it.</summary>
    public string RemoveVariableWarning(int alerts) => alerts == 0 ? RemoveWarning : $"{AlertsRemoved(alerts)} {RemoveWarning}";

    /// <summary>A condition as the user would read it out, such as "Level: greater than 80 cm, hysteresis 2".</summary>
    public string Condition(string variable, Comparison comparison, string? unit) => $"{variable}: {ComparisonName(comparison.Kind).ToLowerInvariant()}{(comparison is Comparison.OfNumber number ? Limits(number, unit) : "")}";

    private string Limits(Comparison.OfNumber number, string? unit)
    {
        var limits = WithUnit(number.High is { } high ? Range(Typed(number.Low), Typed(high)) : Typed(number.Low), unit, " ", "");
        return number.Hysteresis == 0 ? $" {limits}" : $" {limits}, {Hysteresis.ToLowerInvariant()} {Typed(number.Hysteresis)}";
    }

    private static string WithUnit(string text, string? unit, string before, string after) => string.IsNullOrEmpty(unit) ? text : $"{text}{before}{unit}{after}";

    /// <summary>Conditions in one text, with a group in parentheses where that matters.</summary>
    public string Joined(Joining joined, IReadOnlyList<(Joining Joined, IReadOnlyList<string> Conditions)> groups) => string.Join(
        $" {NameOf(joined)} ",
        groups.Select(group => (string.Join($" {NameOf(group.Joined)} ", group.Conditions), group.Conditions.Count > 1 && groups.Count > 1) is (var text, var isGroup) && isGroup ? $"({text})" : text));

    /// <summary>What a condition found when its alert triggered.</summary>
    public string ConditionFound(ConditionSnapshot condition) => $"{Condition(condition.Variable, condition.Comparison, condition.Display?.Unit)} · {ValueFound(condition)}";

    private string ValueFound(ConditionSnapshot condition) =>
        condition.Value is { } value ? ValueOf(value, condition.Display) + " · " + ResultOf(condition.IsTrue) : NoCurrentValue;

    private string ValueOf(VariableValue value, NumberDisplay? display) => WithUnit(ValueFormat.Show(value, display, Numbers), display?.Unit, " ", "");

    private string ResultOf(bool? isTrue) => isTrue switch
    {
        true => ConditionMet,
        false => ConditionNotMet,
        null => ConditionUnknown,
    };

    private string NameOf(Joining joined) => joined == Joining.All ? And : Or;

    /// <summary>Which variables observe an address, on what leads to them.</summary>
    public string ObservedAs(IEnumerable<string> variables) => ObservedAs(string.Join(", ", variables.Select(name => $"\"{name}\"")));
    protected abstract string ObservedAs(string variables);
    public abstract string VariableExists(string variable);
    public abstract string VariableNameInUse { get; }
    public abstract string TextLength(int max);
    public abstract string TestReading { get; }
    public abstract string TestResult { get; }
    public abstract string CannotTest { get; }
    public abstract string InterpretationLabel { get; }
    public abstract string Scale { get; }
    public abstract string ScaleAccepted { get; }
    public abstract string Offset { get; }
    public abstract string OffsetAccepted { get; }
    public abstract string Unit { get; }
    public abstract string Decimals { get; }
    public abstract string AsciiText { get; }
    public abstract string SingleBit { get; }
    public abstract string OrderLabel { get; }
    public abstract string Registers { get; }
    public abstract string RegistersHint { get; }
    public abstract string SwapsBytes { get; }
    public abstract string BitHint { get; }
    public abstract string StateHint { get; }
    public abstract string TextOfRegisters(int registers);
    public abstract string OrderDetail(RegisterOrder order);
    protected abstract string VariablesRemoved(int count);
    protected abstract string UnsignedInteger(int bits);
    protected abstract string SignedInteger(int bits);
    protected abstract string FloatingPoint(int bits);

    /// <summary>The decimal separator of the language. It does not depend on what the system knows about it.</summary>
    public abstract NumberFormatInfo Numbers { get; }

    /// <summary>In few characters, with the names that manuals of devices use. Null where there is nothing to interpret.</summary>
    public string? Interpretation(Interpretation interpretation) => interpretation switch
    {
        Domain.Variables.Interpretation.State => null,
        Domain.Variables.Interpretation.Bit(var position) => $"bit {position.Value}",
        Domain.Variables.Interpretation.Text(var length, _) => TextOfRegisters(length.Value),
        Domain.Variables.Interpretation.Number number when number.Quantity == 1 => CodeOf(number.Type),
        Domain.Variables.Interpretation.Number number => $"{CodeOf(number.Type)} · {OrderName(number.Order)}",
        _ => throw new ArgumentOutOfRangeException(nameof(interpretation)),
    };

    /// <summary>In words, for who chooses it.</summary>
    public string NumberName(NumberType type)
    {
        var bits = type.Registers() * 16;
        return type switch
        {
            NumberType.UInt16 or NumberType.UInt32 or NumberType.UInt64 => UnsignedInteger(bits),
            NumberType.Int16 or NumberType.Int32 or NumberType.Int64 => SignedInteger(bits),
            _ => FloatingPoint(bits),
        };
    }

    public static string OrderName(RegisterOrder order) => order.ToString().ToUpperInvariant();

    private static string CodeOf(NumberType type) => type.ToString().ToLowerInvariant();

    protected abstract string AddressesOf(string area, int first, int last);

    /// <summary>The specification gives these names only in English, and the interface keeps them.</summary>
    private static string AreaPlural(ModbusArea area) => area switch
    {
        ModbusArea.Coils => "coils",
        ModbusArea.DiscreteInputs => "discrete inputs",
        ModbusArea.HoldingRegisters => "holding registers",
        ModbusArea.InputRegisters => "input registers",
        _ => throw new ArgumentOutOfRangeException(nameof(area)),
    };

    public string AreaName(ModbusArea area) => area switch
    {
        ModbusArea.Coils => Coils,
        ModbusArea.DiscreteInputs => DiscreteInputs,
        ModbusArea.HoldingRegisters => HoldingRegisters,
        ModbusArea.InputRegisters => InputRegisters,
        _ => throw new ArgumentOutOfRangeException(nameof(area)),
    };

    public abstract string Reading { get; }
    public abstract string Area { get; }
    public abstract string Coils { get; }
    public abstract string DiscreteInputs { get; }
    public abstract string HoldingRegisters { get; }
    public abstract string InputRegisters { get; }
    public abstract string Address { get; }
    public abstract string AddressBase { get; }
    public abstract string BaseZero { get; }
    public abstract string BaseOne { get; }
    public abstract string WillSendAddress(int address);
    public abstract string Quantity { get; }
    public abstract string Read { get; }
    public abstract string Cancel { get; }
    public abstract string Running { get; }
    public abstract string Updating(int milliseconds);
    public abstract string Stop { get; }
    public abstract string ReadingPaused { get; }
    public abstract string NothingRead { get; }

    public abstract string SentAddress { get; }
    public abstract string Value { get; }
    public abstract string Unsigned { get; }
    public abstract string Signed { get; }
    public abstract string Hexadecimal { get; }
    public abstract string Bits { get; }
    public abstract string HostNotFound { get; }
    public abstract string Refused { get; }
    public abstract string NetworkUnreachable { get; }
    public abstract string ConnectTimeout(int milliseconds);
    public abstract string ResponseTimeout(int milliseconds);
    public abstract string ClosedByServer { get; }
    public abstract string MalformedResponse { get; }
    public abstract string Cancelled { get; }
    public abstract string ConnectionFailed { get; }

    /// <summary>Why a file of profiles was refused.</summary>
    public string ProfileFile(ProfileFileOutcome refused) => refused switch
    {
        ProfileFileOutcome.CannotOpen(var failure) => StorageFailure(failure),
        ProfileFileOutcome.NewerVersion => ProfileFileNewer,
        ProfileFileOutcome.NoProfile => ProfileFileEmpty,
        ProfileFileOutcome.InvalidProfile(var position, var name) => InvalidProfile(position, name),
        _ => NotAProfileFile,
    };

    public string StorageFailure(StorageFailure failure) => failure switch
    {
        Application.Configuration.StorageFailure.NewerVersion => ConfigurationNewer,
        Application.Configuration.StorageFailure.AccessDenied => AccessDenied,
        Application.Configuration.StorageFailure.CannotOpen => CannotOpenFile,
        Application.Configuration.StorageFailure.DiskFull => DiskFull,
        Application.Configuration.StorageFailure.InUse => FileInUse,
        Application.Configuration.StorageFailure.NameInUse => NameInUse,
        Application.Configuration.StorageFailure.Conflict => ChangedElsewhere,
        Application.Configuration.StorageFailure.Damaged => FileDamaged,
        _ => FileFailed,
    };

    /// <summary>What a gateway says instead of the device.</summary>
    public abstract string DeviceUnreachable { get; }
    public abstract string PortNotFound(string port);
    public abstract string PortInUse(string port);
    public abstract string PortDenied(string port);
    public abstract string PortLost(string port);

    /// <summary>What a user of Linux has to do to be allowed to use a serial port.</summary>
    protected abstract string PortGroup { get; }

    public string Failure(ConnectionFailure failure, ConnectionSettings settings) => settings is RtuSettings { Line.Port.Value: var port }
        ? failure switch
        {
            ConnectionFailure.PortNotFound => PortNotFound(port),
            ConnectionFailure.PortInUse => PortInUse(port),
            ConnectionFailure.PortDenied => OperatingSystem.IsLinux() ? $"{PortDenied(port)}. {PortGroup}" : PortDenied(port),
            ConnectionFailure.PortLost => PortLost(port),
            _ => Failure(failure, settings.Timeout.Value),
        }
        : Failure(failure, settings.Timeout.Value);

    private string Failure(ConnectionFailure failure, int timeout) => failure switch
    {
        ConnectionFailure.HostNotFound => HostNotFound,
        ConnectionFailure.Refused => Refused,
        ConnectionFailure.NetworkUnreachable => NetworkUnreachable,
        ConnectionFailure.ConnectTimeout => ConnectTimeout(timeout),
        ConnectionFailure.ResponseTimeout => ResponseTimeout(timeout),
        ConnectionFailure.ClosedByServer => ClosedByServer,
        ConnectionFailure.MalformedResponse => MalformedResponse,
        ConnectionFailure.DeviceUnreachable => DeviceUnreachable,
        ConnectionFailure.Cancelled => Cancelled,
        _ => ConnectionFailed,
    };

    /// <summary>The code in two hexadecimal digits and the name that the Modbus specification gives it.</summary>
    public abstract string DeviceException(byte code);
}
