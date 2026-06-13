namespace Nezihotel.Core.Models;

public sealed class TcmbCurrencyLookupException : Exception
{
    public TcmbCurrencyLookupException(string message, IReadOnlyList<ValidationMessage> messages)
        : base(message)
    {
        Messages = messages;
    }

    public IReadOnlyList<ValidationMessage> Messages { get; }
}
