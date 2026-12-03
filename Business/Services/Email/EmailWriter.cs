using Core.Enums;
using Core.Models;
using Core.System;
using Core.Translations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Localization;
using System.Globalization;

namespace Business.Services.Email
{
    // Every mail the app writes, worded in one place.
    //
    // All of them are in Greek, whatever language the screen that sent them was in. The member
    // reads the mail, not the trainer or administrator whose click sent it, and they used to get
    // it in that person's language. The texts still live in the translation files, Greek
    // included, so they can be corrected without a build.
    //
    // A member is greeted without their name: Greek names change when you address somebody
    // (Αλέξης, Αλέξη), and getting it wrong reads as careless.
    public class EmailWriter : IEmailWriter
    {
        // The language every mail is written in. The translations are found by this name.
        public static readonly CultureInfo Language = CultureInfo.GetCultureInfo("el");

        private readonly IStringLocalizer _localizer;
        private readonly string _gymName;
        private readonly string _siteUrl;

        public EmailWriter(IStringLocalizer localizer, IConfiguration configuration, TokenSettings tokenSettings)
        {
            _localizer = localizer;
            _gymName = configuration["Gmail:FromName"]?.Trim() ?? string.Empty;
            _siteUrl = tokenSettings.Issuer.TrimEnd('/');
        }

        // Where the buttons go. The profile opens on the tab its name gives; the booking page on
        // the member's own list.
        private string SubscriptionsUrl => $"{_siteUrl}/users/profile?tab=subscriptions";

        private string BookingsUrl => $"{_siteUrl}/appointment?tab=my-bookings";


        // ================================================================
        // Subscriptions
        // ================================================================

        // Sent once, on the attendance that leaves exactly one. It used to end with "this was
        // your last remaining subscription" under a heading saying one was left.
        public EmailMessage LastSubscriptionLeft(string trainGroupTitle, DateTime attendanceDate, int balance)
        {
            return InGreek(() =>
            {
                string subject = Text(TranslationKeys.Only_one_subscription_left);

                // A session written in by hand has no group to name.
                List<(string Label, string Value)> details = new List<(string Label, string Value)>();
                if (!string.IsNullOrWhiteSpace(trainGroupTitle))
                    details.Add((Text(TranslationKeys.Session), trainGroupTitle.Trim()));
                details.Add((Text(TranslationKeys.Attendance_date), LongDate(attendanceDate)));
                details.Add(BalanceLine(balance));

                EmailLayout layout = Begin(subject)
                    .Paragraph(Text(TranslationKeys.Your_attendance_was_recorded))
                    .Details(details)
                    .Paragraph(Text(TranslationKeys.Renew_before_you_use_the_last_one))
                    .Button(Text(TranslationKeys.Ask_for_more_subscriptions), SubscriptionsUrl);

                return new EmailMessage(subject, Finish(layout, subject));
            });
        }

        public EmailMessage SubscriptionsAdded(int added, int balance, string comment)
        {
            return InGreek(() => SubscriptionMail(
                Text(TranslationKeys.Subscription_Renewed),
                Text(TranslationKeys.Subscriptions_were_added_to_your_account),
                [(Text(TranslationKeys.Subscriptions_added), Number(added)), BalanceLine(balance)],
                comment,
                Text(TranslationKeys.See_you_at_training)));
        }

        // What was granted next to what was asked for, as the two need not be the same.
        public EmailMessage RequestApproved(int? requested, int added, int balance, string comment)
        {
            return InGreek(() => SubscriptionMail(
                Text(TranslationKeys.Your_subscription_request_was_approved),
                Text(TranslationKeys.Subscriptions_were_added_to_your_account),
                [.. RequestedLine(requested), (Text(TranslationKeys.Subscriptions_added), Number(added)), BalanceLine(balance)],
                comment,
                Text(TranslationKeys.See_you_at_training)));
        }

        // Somebody turned down wants to know what to do next, not only that the answer was no.
        public EmailMessage RequestRejected(int? requested, int balance, string comment)
        {
            return InGreek(() => SubscriptionMail(
                Text(TranslationKeys.Subscription_Request_Answered),
                Text(TranslationKeys.Your_request_was_not_approved_this_time),
                [.. RequestedLine(requested), BalanceLine(balance)],
                comment,
                Text(TranslationKeys.Talk_to_your_trainer_or_send_a_new_request_from_your_profile)));
        }

        // Deleting a waiting request moves no balance, so a "correction" would say nothing true.
        public EmailMessage RequestCancelled(int? requested, int balance, string comment)
        {
            return InGreek(() => SubscriptionMail(
                Text(TranslationKeys.Subscription_Request_Answered),
                Text(TranslationKeys.Your_subscription_request_was_cancelled),
                [.. RequestedLine(requested), BalanceLine(balance)],
                comment,
                Text(TranslationKeys.Talk_to_your_trainer_or_send_a_new_request_from_your_profile)));
        }

        // A rejected entry never counted, so there is no number worth quoting, only the balance.
        public EmailMessage SubscriptionsRemoved(int removed, int balance, string comment)
        {
            return InGreek(() =>
            {
                List<(string Label, string Value)> details = new List<(string Label, string Value)>();
                if (removed > 0)
                    details.Add((Text(TranslationKeys.Subscriptions_removed), Number(removed)));
                details.Add(BalanceLine(balance));

                return SubscriptionMail(
                    Text(TranslationKeys.Subscription_Adjusted),
                    Text(TranslationKeys.Subscriptions_were_removed_from_your_account),
                    details,
                    comment,
                    Text(TranslationKeys.If_you_have_any_questions_talk_to_your_trainer));
            });
        }

        private EmailMessage SubscriptionMail(string subject, string intro, List<(string Label, string Value)> details, string comment, string closing)
        {
            EmailLayout layout = Begin(subject)
                .Paragraph(intro)
                .Details(details);

            // Whatever the administrator typed, as they typed it.
            if (!string.IsNullOrWhiteSpace(comment))
                layout.Note(Text(TranslationKeys.Note_from_your_trainer), comment.Trim());

            layout
                .Paragraph(closing)
                .Button(Text(TranslationKeys.See_your_subscriptions), SubscriptionsUrl);

            return new EmailMessage(subject, Finish(layout, subject));
        }

        private List<(string Label, string Value)> RequestedLine(int? requested)
        {
            return requested == null
                ? []
                : [(Text(TranslationKeys.Subscriptions_requested), Number(requested.Value))];
        }

        // A member is never shown a minus sign. What is owed reads as subscriptions missing, the
        // way the balance reads on screen.
        private (string Label, string Value) BalanceLine(int balance)
        {
            return balance < 0
                ? (Text(TranslationKeys.Missing_subscriptions), Number(Math.Abs(balance)))
                : (Text(TranslationKeys.Remaining_subscriptions), Number(balance));
        }


        // ================================================================
        // Bookings
        // ================================================================

        // Only what changed: a section with nothing in it is left out. Every booking says which
        // group, which day and which hour, where the mail used to list bare dates, and English
        // weekday names, under a "No bookings were added" that read like a system log.
        public EmailMessage Booking(List<TrainGroupParticipant> added, List<TrainGroupParticipant> removed, bool hasAddFiles, bool hasCancelFiles)
        {
            return InGreek(() =>
            {
                // One-offs a new recurring booking covers are cancelled so they do not hold a second
                // place on the day. To the member they are not cancelled: they are in the new one.
                List<TrainGroupParticipant> givenUp = removed.Where(x => CoveringBooking(x, added) == null).ToList();

                // A booking stopped from a later date keeps the sessions before it: it is not
                // cancelled, and a mail that said so would be wrong about those.
                List<TrainGroupParticipant> stopping = givenUp.Where(x => StopsFrom(x) != null).ToList();
                List<TrainGroupParticipant> cancelled = givenUp.Where(x => StopsFrom(x) == null).ToList();

                string subject = Text(
                    added.Count > 0 ? TranslationKeys.Booking_Confirmation
                    : cancelled.Count > 0 ? TranslationKeys.Booking_Cancellation
                    : TranslationKeys.Booking_change);

                EmailLayout layout = Begin(subject)
                    .Paragraph(Text(TranslationKeys.Here_are_the_changes_to_your_bookings));

                if (added.Count > 0)
                {
                    layout.Section(Text(added.Count == 1 ? TranslationKeys.New_booking : TranslationKeys.New_bookings));

                    foreach (TrainGroupParticipant booking in added)
                        layout.Item(booking.TrainGroup.Title, WhenOf(booking, true), NotesOfAdded(booking, removed, added));
                }

                if (stopping.Count > 0)
                {
                    layout.Section(Text(stopping.Count == 1 ? TranslationKeys.Stopping_booking : TranslationKeys.Stopping_bookings));

                    foreach (TrainGroupParticipant booking in stopping)
                        layout.Item(booking.TrainGroup.Title, WhenOf(booking, false),
                            [Text(TranslationKeys.Stops_from_0_The_sessions_before_that_date_stay_booked, ShortDate(StopsFrom(booking)!.Value))]);
                }

                if (cancelled.Count > 0)
                {
                    layout.Section(Text(cancelled.Count == 1 ? TranslationKeys.Cancelled_booking : TranslationKeys.Cancelled_bookings));

                    foreach (TrainGroupParticipant booking in cancelled)
                        layout.Item(booking.TrainGroup.Title, WhenOf(booking, false), []);
                }

                // How to use the files, only as far as there are any. An "add" file can also be a
                // stopped booking again with its end, and a "cancel" file the old entry of a one-off
                // a new booking took in, so the lines say what the files do, not what happened.
                if (hasAddFiles || hasCancelFiles)
                {
                    layout
                        .Section(Text(TranslationKeys.In_your_calendar))
                        .Paragraph(Text(TranslationKeys.The_attached_ics_files_bring_these_changes_into_your_calendar));

                    if (hasAddFiles)
                        layout.Paragraph(Text(TranslationKeys.Open_each_file_that_starts_with_add_it_adds_or_updates_the_session));

                    if (hasCancelFiles)
                        layout.Paragraph(Text(TranslationKeys.Open_each_file_that_starts_with_cancel_it_takes_off_what_no_longer_applies));
                }

                layout.Button(Text(TranslationKeys.My_bookings), BookingsUrl);

                return new EmailMessage(subject, Finish(layout, subject));
            });
        }

        // The new recurring booking that covers a one-off, as the booking page decided it.
        private static TrainGroupParticipant? CoveringBooking(TrainGroupParticipant oneOff, List<TrainGroupParticipant> added)
        {
            if (oneOff.SelectedDate == null)
                return null;

            DateTime day = oneOff.SelectedDate.Value.Date;

            return added.FirstOrDefault(x =>
                BookingRules.IsRecurring(x)
                && x.TrainGroupDateId == oneOff.TrainGroupDateId
                && day >= (x.RecurringStartOnDate ?? x.CreatedOn).Date);
        }

        // A recurring booking can start with dates it has no place on, because they were full,
        // and with one-offs it now covers. Both are saved on the booking itself.
        private List<string> NotesOfAdded(TrainGroupParticipant booking, List<TrainGroupParticipant> removed, List<TrainGroupParticipant> added)
        {
            List<string> notes = new List<string>();

            if (!BookingRules.IsRecurring(booking))
                return notes;

            List<DateTime> fullDates = booking.TrainGroupParticipantUnavailableDates
                .Select(x => x.UnavailableDate.Date)
                .Distinct()
                .Order()
                .ToList();

            foreach (DateTime fullDate in fullDates)
                notes.Add(Text(TranslationKeys.On_0_the_group_is_full_so_you_have_no_place_that_day, ShortDate(fullDate)));

            if (fullDates.Count > 0)
                notes.Add(Text(TranslationKeys.If_a_place_opens_up_you_can_rejoin_from_your_bookings));

            foreach (TrainGroupParticipant oneOff in removed.Where(x => CoveringBooking(x, added) == booking).OrderBy(x => x.SelectedDate))
                notes.Add(Text(TranslationKeys.Your_one_off_booking_on_0_is_now_part_of_this_one, ShortDate(oneOff.SelectedDate!.Value)));

            return notes;
        }

        // The date a recurring booking stops from, when it keeps sessions before it. One stopped
        // on or before its first session keeps none, and is simply cancelled.
        private static DateTime? StopsFrom(TrainGroupParticipant booking)
        {
            if (!BookingRules.IsRecurring(booking) || booking.RecurringEndOnDate == null)
                return null;

            DateTime end = booking.RecurringEndOnDate.Value.Date;
            DateTime start = (booking.RecurringStartOnDate ?? booking.CreatedOn).Date;

            return end > start ? end : null;
        }

        // "Τετάρτη 5 Μαρτίου 2031 · 18:00–19:00", or "Κάθε Τετάρτη · 18:00–19:00 · από τις 5
        // Μαρτίου 2031" for a recurring one. The hour is the one the booking page shows.
        private string WhenOf(TrainGroupParticipant booking, bool withStart)
        {
            string hours = HoursOf(booking.TrainGroup);

            if (booking.SelectedDate != null)
                return Joined(LongDate(booking.SelectedDate.Value), hours);

            TrainGroupDate date = booking.TrainGroupDate;

            if (date.TrainGroupDateType == TrainGroupDateTypeEnum.FIXED_DAY)
                return Joined(date.FixedDay == null ? string.Empty : LongDate(date.FixedDay.Value), hours);

            string repeats = date.TrainGroupDateType == TrainGroupDateTypeEnum.DAY_OF_MONTH
                ? Text(TranslationKeys.Every_0_of_the_month, Number(date.RecurrenceDayOfMonth ?? 0))
                : date.RecurrenceDayOfWeek == null
                    ? string.Empty
                    : Text(TranslationKeys.Every_0, Language.DateTimeFormat.GetDayName(date.RecurrenceDayOfWeek.Value));

            string from = withStart && booking.RecurringStartOnDate != null
                ? Text(TranslationKeys.From_0, ShortDate(booking.RecurringStartOnDate.Value))
                : string.Empty;

            return Joined(repeats, hours, from);
        }

        private static string HoursOf(TrainGroup trainGroup)
        {
            DateTime start = BookingRules.SessionStart(trainGroup, DateTime.MinValue);
            TimeSpan length = trainGroup.Duration.TimeOfDay;

            return length > TimeSpan.Zero
                ? $"{start:HH:mm}–{start.Add(length):HH:mm}"
                : $"{start:HH:mm}";
        }

        private static string Joined(params string[] parts)
        {
            return string.Join(" · ", parts.Where(x => !string.IsNullOrWhiteSpace(x)));
        }


        // ================================================================
        // Account
        // ================================================================

        public EmailMessage PasswordReset(string resetLink)
        {
            return InGreek(() =>
            {
                string subject = Text(TranslationKeys.Reset_your_password);

                EmailLayout Opening() => Begin(subject)
                    .Paragraph(Text(TranslationKeys.We_received_a_request_to_reset_your_password));

                EmailLayout sent = Opening()
                    .Button(Text(TranslationKeys.Choose_a_new_password), resetLink)
                    .Paragraph(Text(TranslationKeys.The_link_works_for_24_hours))
                    .Link(Text(TranslationKeys.If_the_button_does_not_work_open_this_link), resetLink)
                    .Paragraph(Text(TranslationKeys.If_you_did_not_ask_for_this_ignore_this_email));

                // Staff read the Emails page, and the link chooses a new password for whoever holds it.
                EmailLayout kept = Opening()
                    .Paragraph(Text(TranslationKeys.The_link_is_in_the_email_only))
                    .Paragraph(Text(TranslationKeys.The_link_works_for_24_hours))
                    .Paragraph(Text(TranslationKeys.If_you_did_not_ask_for_this_ignore_this_email));

                return new EmailMessage(subject, Finish(sent, subject), Finish(kept, subject));
            });
        }


        // ================================================================
        // The gym's own
        // ================================================================

        // The gym's name at the top and nothing more: the mail brings its own greeting and its own
        // name at the end, and a second of either would read as a mistake.
        public EmailMessage FromTheGym(string subject, string body)
        {
            return new EmailMessage(subject, new EmailLayout().Html(body).Render(subject, _gymName));
        }


        // ================================================================
        // Helpers
        // ================================================================

        private EmailLayout Begin(string heading)
        {
            return new EmailLayout()
                .Heading(heading)
                .Paragraph(Text(TranslationKeys.Email_greeting));
        }

        private string Finish(EmailLayout layout, string subject)
        {
            return layout
                .SignOff(Text(TranslationKeys.Email_sign_off), _gymName)
                .Render(subject, _gymName);
        }

        private string Text(string key)
        {
            return _localizer[key].Value;
        }

        private string Text(string key, string argument)
        {
            return _localizer[key, argument].Value;
        }

        // "Τετάρτη 5 Μαρτίου 2031".
        private static string LongDate(DateTime date)
        {
            return date.Date.ToString("dddd d MMMM yyyy", Language);
        }

        // "5 Μαρτίου 2031", for after "στις" or "από τις".
        private static string ShortDate(DateTime date)
        {
            return date.Date.ToString("d MMMM yyyy", Language);
        }

        private static string Number(int number)
        {
            return number.ToString(CultureInfo.InvariantCulture);
        }

        // The translator reads the language from the culture of the moment, so the culture is
        // Greek while the mail is written and back to the request's own afterwards.
        private static TResult InGreek<TResult>(Func<TResult> write)
        {
            CultureInfo culture = CultureInfo.CurrentCulture;
            CultureInfo uiCulture = CultureInfo.CurrentUICulture;

            try
            {
                CultureInfo.CurrentCulture = Language;
                CultureInfo.CurrentUICulture = Language;

                return write();
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
                CultureInfo.CurrentUICulture = uiCulture;
            }
        }
    }
}
