namespace Business.Services.Email
{
    // A mail ready to go: its subject and its html. StoredBody is what the Emails page keeps
    // in its place, for a mail with a way into somebody's account in it; null keeps the
    // mail as sent.
    public sealed record EmailMessage(string Subject, string Body, string? StoredBody = null);
}
