// Types that break the Desktop rules on purpose. DesktopRulesTests proves that each one is reported.
#pragma warning disable IDE0130 // The namespaces imitate the product, not this folder.

namespace Samples.Infrastructure
{
    internal static class Database
    {
        public static int Open() => 1;
    }
}

namespace Samples.Domain
{
    internal sealed class Variable;
}

namespace Samples.Desktop.Composition
{
    internal static class AllowedRoot
    {
        public static int Start() => Infrastructure.Database.Open();
    }
}

namespace Samples.Desktop.Shell
{
    internal static class UsesInfrastructure
    {
        public static int Start() => Infrastructure.Database.Open();
    }

    internal static class UsesInfrastructureInLambda
    {
        public static Func<int> Start() => () => Infrastructure.Database.Open();
    }
}

namespace Samples.Desktop.Components.Ui
{
    internal class AllowedUi;

    internal sealed class AllowedCard : AllowedUi;

    internal sealed class UiUsesShared
    {
        public Shared.AllowedShared? Value { get; set; }
    }

    internal sealed class UiUsesDomain
    {
        public Domain.Variable? Value { get; set; }
    }
}

namespace Samples.Desktop.Components.Shared
{
    internal class AllowedShared
    {
        public Ui.AllowedUi? Ui { get; set; }
        public Domain.Variable? Variable { get; set; }
    }

    internal sealed class SharedUsesScreen
    {
        public Screens.Alerts.AlertsView? Value { get; set; }
    }
}

namespace Samples.Desktop.Screens.Alerts
{
    internal sealed class AlertsView
    {
        public Components.AlertForm? AllowedForm { get; set; }
    }
}

namespace Samples.Desktop.Screens.Alerts.Components
{
    internal sealed class AlertForm
    {
        public Desktop.Components.Ui.AllowedUi? AllowedUi { get; set; }
        public Desktop.Components.Shared.AllowedShared? AllowedShared { get; set; }
    }
}

namespace Samples.Desktop.Screens.Variables
{
    internal sealed class ScreenUsesOtherScreen
    {
        public Alerts.Components.AlertForm? Value { get; set; }
    }
}
