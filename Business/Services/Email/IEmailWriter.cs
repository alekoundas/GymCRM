using Core.Models;

namespace Business.Services.Email
{
    // The words of every mail the app sends, in one place and one layout. Each method gives
    // back the finished mail; sending or queueing it is the caller's business.
    public interface IEmailWriter
    {
        // The attendance that has just left the member with one subscription.
        EmailMessage LastSubscriptionLeft(string trainGroupTitle, DateTime attendanceDate, int balance);

        // Subscriptions an administrator added without being asked.
        EmailMessage SubscriptionsAdded(int added, int balance, string comment);

        EmailMessage RequestApproved(int? requested, int added, int balance, string comment);

        EmailMessage RequestRejected(int? requested, int balance, string comment);

        // A request an administrator deleted while it was still waiting for an answer.
        EmailMessage RequestCancelled(int? requested, int balance, string comment);

        // An entry an administrator deleted after it was decided. removed is what it had added.
        EmailMessage SubscriptionsRemoved(int removed, int balance, string comment);

        // What a booking, a cancellation or a stopped booking changed, and how to bring the
        // calendar files that go with it into a calendar.
        EmailMessage Booking(List<TrainGroupParticipant> added, List<TrainGroupParticipant> removed, bool hasAddFiles, bool hasCancelFiles);

        // The link goes in the mail, and the copy the Emails page keeps goes without it.
        EmailMessage PasswordReset(string resetLink);

        // A mail the gym wrote itself, put in the same frame and otherwise left as written.
        EmailMessage FromTheGym(string subject, string body);
    }
}
