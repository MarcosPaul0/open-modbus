namespace OpenModbus.Desktop.Screens.Connections;

internal sealed class FilePickerUnavailableException(Exception? cause = null) : Exception("The system could not offer a file of this computer.", cause);
