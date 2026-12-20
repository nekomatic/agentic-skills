using System;

namespace Contoso.StatusToolWindow
{
    internal sealed record StatusMessage(DateTimeOffset Timestamp, string Text);

    internal sealed class StatusMessenger
    {
        public event EventHandler<StatusMessage>? StatusPosted;

        public void Post(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            StatusPosted?.Invoke(this, new StatusMessage(DateTimeOffset.UtcNow, text));
        }
    }
}
