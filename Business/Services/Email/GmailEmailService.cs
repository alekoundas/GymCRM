using Business.Services.CalendarService;
using Core.Dtos.Mail;
using Core.Enums;
using Core.Models;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Gmail.v1;
using Google.Apis.Gmail.v1.Data;
using Google.Apis.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MimeKit;
using MimeKit.Utils;
using System.Text;
using System.Text.Json;

namespace Business.Services.Email
{
    public class GmailEmailService : IEmailService
    {
        private readonly IDataService _dataService;
        private readonly IConfiguration _configuration;
        private readonly IEmailWriter _emailWriter;
        private readonly ICalendarService _calendarService;
        private readonly ILogger<GmailEmailService> _logger;

        public GmailEmailService(
            IDataService dataService,
            IConfiguration configuration,
            IEmailWriter emailWriter,
            ICalendarService calendarService,
            ILogger<GmailEmailService> logger)
        {
            _dataService = dataService;
            _configuration = configuration;
            _emailWriter = emailWriter;
            _calendarService = calendarService;
            _logger = logger;
        }

        // One Gmail client for the life of the service. Building it costs a round trip
        // to Google for the access token, so a batch of mails must not pay that each time.
        private GmailService? _gmailService;

        private async Task<GmailService> GetGmailServiceAsync()
        {
            if (_gmailService != null)
                return _gmailService;

            List<GoogleRefreshToken> dbtokens = await _dataService.GoogleRefreshTokens.ToListAsync();

            string? clientId = _configuration["Gmail:ClientId"];
            string? clientSecret = _configuration["Gmail:ClientSecret"];
            string? refreshToken = dbtokens.Count == 1 ? dbtokens[0].RefreshToken : null;
            string? username = _configuration["Gmail:Email"];

            if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret) ||
                string.IsNullOrWhiteSpace(refreshToken) || string.IsNullOrWhiteSpace(username))
            {
                // A missing token row used to return quietly, which reported success for
                // mail that never left. It has to be loud so the queue can record it.
                _logger.LogError("Gmail API configuration is incomplete: ClientId={ClientId}, ClientSecret={ClientSecret}, RefreshToken={RefreshToken}, Username={Username}, TokenRows={TokenRows}",
                    clientId, string.IsNullOrWhiteSpace(clientSecret) ? clientSecret : "[REDACTED]", refreshToken != null ? "[REDACTED]" : null, username, dbtokens.Count);
                throw new InvalidOperationException("Gmail API configuration is incomplete.");
            }

            GoogleCredential credential = GoogleCredential
                .FromJson($@"{{
                    ""client_id"": ""{clientId}"",
                    ""client_secret"": ""{clientSecret}"",
                    ""refresh_token"": ""{refreshToken}"",
                    ""type"": ""authorized_user""
                }}")
                .CreateScoped(GmailService.Scope.GmailSend);

            // Initialize Gmail service.
            _gmailService = new GmailService(new BaseClientService.Initializer
            {
                HttpClientInitializer = credential,
                ApplicationName = "RosaCoreLab"
            });

            return _gmailService;
        }

        // The send itself. It writes no history - each caller knows what it wants recorded.
        private async Task SendRawAsync(string to, string subject, string htmlBody, List<(string Content, string FileName)>? attachments)
        {
            GmailService service = await GetGmailServiceAsync();
            string username = _configuration["Gmail:Email"]!;
            string? fromName = _configuration["Gmail:FromName"];

            try
            {
                // Create email.
                var mimeMessage = new MimeMessage();
                mimeMessage.From.Add(new MailboxAddress(fromName, username));
                mimeMessage.To.Add(new MailboxAddress(to, to));
                mimeMessage.Subject = Encoding.UTF8.GetString(Rfc2047.EncodeText(Encoding.UTF8, subject));
                var bodyBuilder = new BodyBuilder
                {
                    TextBody = htmlBody,
                    HtmlBody = htmlBody
                };

                // Add attachments if provided
                if (attachments != null && attachments.Any())
                {
                    foreach (var (content, fileName) in attachments)
                    {
                        // .ics is text/calendar MIME type
                        var attachment = new MimePart("text", "calendar")
                        {
                            Content = new MimeContent(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(content))),
                            ContentDisposition = new ContentDisposition(ContentDisposition.Attachment)
                            {
                                FileName = Path.GetFileName(fileName)
                            },
                        };
                        bodyBuilder.Attachments.Add(attachment);
                    }
                }

                mimeMessage.Body = bodyBuilder.ToMessageBody();

                // Convert to raw base64.
                using var stream = new MemoryStream();
                await mimeMessage.WriteToAsync(stream);
                var rawMessage = Convert.ToBase64String(stream.ToArray())
                    .Replace('+', '-')
                    .Replace('/', '_')
                    .Replace("=", "");

                // Send email.
                var message = new Message { Raw = rawMessage };
                var request = service.Users.Messages.Send(message, username);
                await request.ExecuteAsync();

                _logger.LogInformation("Email sent successfully to {To}", to);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send email to {To}", to);
                throw new InvalidOperationException($"Failed to send email: {ex.Message}", ex);
            }
        }

        public async Task SendEmailAsync(string to, string subject, string htmlBody, List<(string Content, string FileName)>? attachments = null, string? storedBody = null)
        {
            await SendRawAsync(to, subject, htmlBody, attachments);

            // Save mail to database.
            User? user = await _dataService.Users.FirstOrDefaultAsync(x => x.Email == to);
            if (user != null)
                await _dataService.Mails.AddAsync(new Mail
                {
                    UserId = user.Id,
                    Subject = subject,
                    Body = storedBody ?? htmlBody,
                    Status = MailStatusEnum.SENT,
                    SentOn = DateTime.UtcNow
                });
        }

        public async Task QueueEmailAsync(List<User> users, string subject, string htmlBody, List<(string Content, string FileName)>? attachments = null)
        {
            string storedAttachments = SerialiseAttachments(attachments);

            List<Mail> mails = users
                .Select(x => new Mail
                {
                    UserId = x.Id,
                    Subject = subject,
                    Body = htmlBody,
                    Status = MailStatusEnum.PENDING,
                    Attachments = storedAttachments
                })
                .ToList();

            await _dataService.Mails.AddRangeAsync(mails);
        }

        public async Task SendQueuedMailAsync(Mail mail)
        {
            await SendRawAsync(mail.User.Email, mail.Subject, mail.Body, DeserialiseAttachments(mail.Attachments));
        }

        private static string SerialiseAttachments(List<(string Content, string FileName)>? attachments)
        {
            if (attachments == null || !attachments.Any())
                return string.Empty;

            return JsonSerializer.Serialize(attachments
                .Select(x => new MailAttachmentDto { FileName = x.FileName, Content = x.Content })
                .ToList());
        }

        private static List<(string Content, string FileName)>? DeserialiseAttachments(string attachments)
        {
            if (string.IsNullOrWhiteSpace(attachments))
                return null;

            List<MailAttachmentDto>? stored = JsonSerializer.Deserialize<List<MailAttachmentDto>>(attachments);
            return stored?.Select(x => (x.Content, x.FileName)).ToList();
        }

        public async Task SendBookingEmailAsync(User user, List<TrainGroupParticipant> emailParticipantsAdd, List<TrainGroupParticipant> emailParticipantsRemove)
        {
            // Nothing changed, so there is nothing to tell.
            if (emailParticipantsAdd.Count == 0 && emailParticipantsRemove.Count == 0)
                return;

            List<(string IcsContent, string FileName)> addIcsList = new List<(string IcsContent, string FileName)>();
            List<(string IcsContent, string FileName)> cancelIcsList = new List<(string IcsContent, string FileName)>();
            string? organizerEmail = _configuration["Gmail:Email"];
            if (organizerEmail != null)
            {
                // A booking stopped from a later date is added again with its end, and what
                // nothing is left of is taken out.
                addIcsList = _calendarService.GenerateAddIcsContents(
                    emailParticipantsAdd, organizerEmail, user.Email, user.Id)
                    .Concat(_calendarService.GenerateEndIcsContents(
                        emailParticipantsRemove, organizerEmail, user.Email, user.Id))
                    .ToList();

                cancelIcsList = _calendarService.GenerateCancelIcsContents(
                    emailParticipantsRemove, organizerEmail, user.Email, user.Id);
            }

            EmailMessage message = _emailWriter.Booking(emailParticipantsAdd, emailParticipantsRemove, addIcsList.Count > 0, cancelIcsList.Count > 0);

            // Queued rather than sent from here: the member is waiting on their booking
            // going through, and should not be waiting on Google as well.
            await QueueEmailAsync(
                new List<User> { user },
                message.Subject,
                message.Body,
                addIcsList.Concat(cancelIcsList).ToList()
            );
        }
    }
}