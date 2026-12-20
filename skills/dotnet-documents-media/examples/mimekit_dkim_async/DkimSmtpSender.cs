using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using MimeKit.Cryptography;
using MimeKit.Utils;
using Org.BouncyCastle.Crypto;

namespace Example.EmailPipeline;

internal sealed record SmtpTransportOptions(
    string Host,
    int Port,
    string Username,
    string Password,
    string FromAddress,
    string DkimDomain,
    string DkimSelector);

internal sealed class DkimSmtpSender(
    SmtpTransportOptions options,
    AsymmetricKeyParameter dkimPrivateKey)
{
    private static readonly HeaderId[] SignedHeaders =
    [
        HeaderId.From,
        HeaderId.To,
        HeaderId.Subject,
        HeaderId.Date,
        HeaderId.MessageId
    ];

    internal async Task SendAsync(
        string recipientAddress,
        string subject,
        string textBody,
        string htmlBody,
        CancellationToken ct)
    {
        if (!MailboxAddress.TryParse(options.FromAddress, out MailboxAddress? from) ||
            !MailboxAddress.TryParse(recipientAddress, out MailboxAddress? to))
        {
            throw new FormatException("Sender or recipient address is invalid.");
        }

        var message = new MimeMessage
        {
            MessageId = MimeUtils.GenerateMessageId(options.DkimDomain),
            Subject = subject
        };
        message.From.Add(from);
        message.To.Add(to);

        var body = new BodyBuilder
        {
            TextBody = textBody,
            HtmlBody = htmlBody
        };
        message.Body = body.ToMessageBody();
        message.Prepare(EncodingConstraint.SevenBit);

        var signer = new DkimSigner(
            dkimPrivateKey,
            options.DkimDomain,
            options.DkimSelector,
            DkimSignatureAlgorithm.RsaSha256)
        {
            HeaderCanonicalizationAlgorithm = DkimCanonicalizationAlgorithm.Relaxed,
            BodyCanonicalizationAlgorithm = DkimCanonicalizationAlgorithm.Relaxed
        };
        signer.Sign(message, SignedHeaders);

        using var client = new SmtpClient();
        await client.ConnectAsync(options.Host, options.Port, SecureSocketOptions.StartTls, ct)
            .ConfigureAwait(false);
        await client.AuthenticateAsync(options.Username, options.Password, ct)
            .ConfigureAwait(false);
        await client.SendAsync(message, ct).ConfigureAwait(false);
        await client.DisconnectAsync(quit: true, ct).ConfigureAwait(false);
    }
}
