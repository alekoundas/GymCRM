using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Business.Services.Email;
using Business.Tests.Fakes;
using Core.Enums;
using Core.Models;
using Core.System;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Localization;
using Tests.Shared;

namespace Business.Tests.Services.Email
{
    /// <summary>
    /// What each mail says, in what order, and where its button goes. Each text shows as its key
    /// in brackets; the Greek itself is checked in the API tests, with the real translations.
    /// </summary>
    public sealed class EmailWriterTests
    {
        private readonly Dictionary<string, string?> _settings = new Dictionary<string, string?>
        {
            ["Gmail:FromName"] = "RosaCoreLab"
        };

        private string _issuer = "https://gym.test";
        private IStringLocalizer _localizer = new FakeLocalizer();

        private EmailWriter Writer()
        {
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(_settings).Build();

            return new EmailWriter(_localizer, configuration, new TokenSettings { Issuer = _issuer });
        }

        // The words a reader sees, in order, one for each piece of text between the tags.
        private static List<string> Seen(string html)
        {
            string body = html[html.IndexOf("<body", StringComparison.Ordinal)..];

            return Regex.Replace(body, "<[^>]*>", "\n")
                .Split('\n')
                .Select(x => WebUtility.HtmlDecode(x).Trim())
                .Where(x => x.Length > 0)
                .ToList();
        }

        // Where its links go.
        private static List<string> Links(string html)
        {
            return Regex.Matches(html, "href=\"([^\"]*)\"")
                .Select(x => WebUtility.HtmlDecode(x.Groups[1].Value))
                .ToList();
        }

        private static readonly DateTime Wednesday = new DateTime(2031, 3, 5);


        // ================================================================
        // The frame
        // ================================================================

        [Fact]
        public void A_gyms_name_is_written_without_the_spaces_around_it()
        {
            _settings["Gmail:FromName"] = "  RosaCoreLab  ";

            EmailMessage message = Writer().SubscriptionsAdded(1, 1, "");

            message.Body.ShouldContain(">RosaCoreLab</td>");
            message.Body.ShouldContain("<strong>RosaCoreLab</strong>");
        }

        // No name at the top and none under the sign-off, rather than an empty line for it.
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void A_gym_with_no_name_signs_off_without_one(string? name)
        {
            _settings["Gmail:FromName"] = name;

            List<string> seen = Seen(Writer().SubscriptionsAdded(1, 1, "").Body);

            seen[0].ShouldBe("[Subscription_Renewed]");
            seen[^1].ShouldBe("[Email_sign_off]");
        }

        [Theory]
        [InlineData("https://gym.test")]
        [InlineData("https://gym.test/")]
        public void A_button_goes_to_the_site_however_its_address_is_written(string issuer)
        {
            _issuer = issuer;

            Links(Writer().SubscriptionsAdded(1, 1, "").Body).ShouldBe(["https://gym.test/users/profile?tab=subscriptions"]);
        }


        // ================================================================
        // Always Greek
        // ================================================================

        private static EmailMessage Write(EmailWriter writer, string mail)
        {
            switch (mail)
            {
                case "last":
                    return writer.LastSubscriptionLeft("Pilates", Wednesday, 1);
                case "added":
                    return writer.SubscriptionsAdded(10, 12, "");
                case "approved":
                    return writer.RequestApproved(10, 10, 12, "");
                case "rejected":
                    return writer.RequestRejected(10, 2, "");
                case "cancelled":
                    return writer.RequestCancelled(10, 2, "");
                case "removed":
                    return writer.SubscriptionsRemoved(10, 2, "");
                case "booking":
                    return writer.Booking([Recurring(Group(), Weekly(), Wednesday)], [OneOff(Group(), Weekly(2), Wednesday)], true, true);
                default:
                    return writer.PasswordReset("https://gym.test/reset");
            }
        }

        private static T InCulture<T>(string name, Func<T> act)
        {
            CultureInfo culture = CultureInfo.CurrentCulture;
            CultureInfo uiCulture = CultureInfo.CurrentUICulture;

            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name);
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name);

                return act();
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
                CultureInfo.CurrentUICulture = uiCulture;
            }
        }

        // The member reads the mail, not the trainer whose German screen sent it. And the
        // request goes on in German afterwards: its own answer is in its own language.
        [Theory]
        [InlineData("last")]
        [InlineData("added")]
        [InlineData("approved")]
        [InlineData("rejected")]
        [InlineData("cancelled")]
        [InlineData("removed")]
        [InlineData("booking")]
        [InlineData("reset")]
        public void Every_text_is_asked_for_in_greek_whatever_the_language_of_the_request(string mail)
        {
            LanguageRecorder recorder = new LanguageRecorder();
            _localizer = recorder;

            string after = InCulture("de", () =>
            {
                Write(Writer(), mail);
                return $"{CultureInfo.CurrentCulture.Name}/{CultureInfo.CurrentUICulture.Name}";
            });

            recorder.Languages.ShouldNotBeEmpty();
            recorder.Languages.ShouldAllBe(x => x == "el/el");
            after.ShouldBe("de/de");
        }

        [Fact]
        public void A_mail_that_could_not_be_written_leaves_the_request_in_its_own_language()
        {
            _localizer = new BrokenLocalizer();

            string after = InCulture("de", () =>
            {
                Should.Throw<InvalidOperationException>(() => Writer().SubscriptionsAdded(1, 1, ""));
                return $"{CultureInfo.CurrentCulture.Name}/{CultureInfo.CurrentUICulture.Name}";
            });

            after.ShouldBe("de/de");
        }

        // Writes down the language each text was asked for in.
        private sealed class LanguageRecorder : IStringLocalizer
        {
            public List<string> Languages { get; } = new List<string>();

            public LocalizedString this[string name]
            {
                get { return Record(name); }
            }

            public LocalizedString this[string name, params object[] arguments]
            {
                get { return Record(name); }
            }

            public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures)
            {
                throw new NotSupportedException();
            }

            private LocalizedString Record(string name)
            {
                Languages.Add($"{CultureInfo.CurrentCulture.Name}/{CultureInfo.CurrentUICulture.Name}");
                return new LocalizedString(name, name);
            }
        }

        private sealed class BrokenLocalizer : IStringLocalizer
        {
            public LocalizedString this[string name]
            {
                get { throw new InvalidOperationException("No translations."); }
            }

            public LocalizedString this[string name, params object[] arguments]
            {
                get { throw new InvalidOperationException("No translations."); }
            }

            public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures)
            {
                throw new NotSupportedException();
            }
        }


        // ================================================================
        // One subscription left
        // ================================================================

        // It used to say one was left and then that this was the last one.
        [Fact]
        public void The_last_subscription_mail_says_one_is_left_and_how_to_get_more()
        {
            EmailMessage message = Writer().LastSubscriptionLeft("Pilates", Wednesday.AddHours(18), 1);

            message.Subject.ShouldBe("[Only_one_subscription_left]");
            message.StoredBody.ShouldBeNull();
            Seen(message.Body).ShouldBe(
            [
                "RosaCoreLab",
                "[Only_one_subscription_left]",
                "[Email_greeting]",
                "[Your_attendance_was_recorded]",
                "[Session]", "Pilates",
                "[Attendance_date]", "Τετάρτη 5 Μαρτίου 2031",
                "[Remaining_subscriptions]", "1",
                "[Renew_before_you_use_the_last_one]",
                "[Ask_for_more_subscriptions]",
                "[Email_sign_off]",
                "RosaCoreLab"
            ]);
            Links(message.Body).ShouldBe(["https://gym.test/users/profile?tab=subscriptions"]);
        }

        // A session written in by hand belongs to no group.
        [Theory]
        [InlineData("")]
        [InlineData("  ")]
        public void A_session_with_no_group_has_no_row_for_it(string title)
        {
            EmailMessage message = Writer().LastSubscriptionLeft(title, Wednesday, 1);

            Seen(message.Body).ShouldNotContain("[Session]");
            Seen(message.Body).ShouldContain("[Attendance_date]");
        }


        // ================================================================
        // Subscriptions
        // ================================================================

        [Fact]
        public void Added_subscriptions_say_how_many_and_how_many_there_are_now()
        {
            EmailMessage message = Writer().SubscriptionsAdded(10, 12, "Καλή συνέχεια!");

            message.Subject.ShouldBe("[Subscription_Renewed]");
            Seen(message.Body).ShouldBe(
            [
                "RosaCoreLab",
                "[Subscription_Renewed]",
                "[Email_greeting]",
                "[Subscriptions_were_added_to_your_account]",
                "[Subscriptions_added]", "10",
                "[Remaining_subscriptions]", "12",
                "[Note_from_your_trainer]", "Καλή συνέχεια!",
                "[See_you_at_training]",
                "[See_your_subscriptions]",
                "[Email_sign_off]",
                "RosaCoreLab"
            ]);
            Links(message.Body).ShouldBe(["https://gym.test/users/profile?tab=subscriptions"]);
        }

        // What was given need not be what was asked for.
        [Fact]
        public void An_approved_request_shows_what_was_asked_for_beside_what_was_given()
        {
            EmailMessage message = Writer().RequestApproved(10, 8, 9, "");

            message.Subject.ShouldBe("[Your_subscription_request_was_approved]");
            Seen(message.Body).ShouldBe(
            [
                "RosaCoreLab",
                "[Your_subscription_request_was_approved]",
                "[Email_greeting]",
                "[Subscriptions_were_added_to_your_account]",
                "[Subscriptions_requested]", "10",
                "[Subscriptions_added]", "8",
                "[Remaining_subscriptions]", "9",
                "[See_you_at_training]",
                "[See_your_subscriptions]",
                "[Email_sign_off]",
                "RosaCoreLab"
            ]);
        }

        [Fact]
        public void A_rejected_request_says_what_to_do_next()
        {
            EmailMessage message = Writer().RequestRejected(10, 2, "");

            message.Subject.ShouldBe("[Subscription_Request_Answered]");
            Seen(message.Body).ShouldBe(
            [
                "RosaCoreLab",
                "[Subscription_Request_Answered]",
                "[Email_greeting]",
                "[Your_request_was_not_approved_this_time]",
                "[Subscriptions_requested]", "10",
                "[Remaining_subscriptions]", "2",
                "[Talk_to_your_trainer_or_send_a_new_request_from_your_profile]",
                "[See_your_subscriptions]",
                "[Email_sign_off]",
                "RosaCoreLab"
            ]);
        }

        // A request deleted while it waited moved nothing, so it is no correction.
        [Fact]
        public void A_cancelled_request_says_it_was_cancelled()
        {
            EmailMessage message = Writer().RequestCancelled(10, 2, "");

            message.Subject.ShouldBe("[Subscription_Request_Answered]");
            Seen(message.Body).ShouldBe(
            [
                "RosaCoreLab",
                "[Subscription_Request_Answered]",
                "[Email_greeting]",
                "[Your_subscription_request_was_cancelled]",
                "[Subscriptions_requested]", "10",
                "[Remaining_subscriptions]", "2",
                "[Talk_to_your_trainer_or_send_a_new_request_from_your_profile]",
                "[See_your_subscriptions]",
                "[Email_sign_off]",
                "RosaCoreLab"
            ]);
        }

        // A request can come from an administrator's own entry, with nothing asked for.
        [Theory]
        [InlineData("approved")]
        [InlineData("rejected")]
        [InlineData("cancelled")]
        public void Nothing_asked_for_is_no_row(string mail)
        {
            EmailWriter writer = Writer();
            EmailMessage message = mail switch
            {
                "approved" => writer.RequestApproved(null, 8, 9, ""),
                "rejected" => writer.RequestRejected(null, 2, ""),
                _ => writer.RequestCancelled(null, 2, "")
            };

            Seen(message.Body).ShouldNotContain("[Subscriptions_requested]");
            Seen(message.Body).ShouldContain("[Remaining_subscriptions]");
        }

        [Fact]
        public void Removed_subscriptions_say_how_many()
        {
            EmailMessage message = Writer().SubscriptionsRemoved(5, 7, "");

            message.Subject.ShouldBe("[Subscription_Adjusted]");
            Seen(message.Body).ShouldBe(
            [
                "RosaCoreLab",
                "[Subscription_Adjusted]",
                "[Email_greeting]",
                "[Subscriptions_were_removed_from_your_account]",
                "[Subscriptions_removed]", "5",
                "[Remaining_subscriptions]", "7",
                "[If_you_have_any_questions_talk_to_your_trainer]",
                "[See_your_subscriptions]",
                "[Email_sign_off]",
                "RosaCoreLab"
            ]);
        }

        // A rejected entry never counted, so deleting it took nothing away.
        [Fact]
        public void Nothing_removed_is_no_row()
        {
            EmailMessage message = Writer().SubscriptionsRemoved(0, 7, "");

            Seen(message.Body).ShouldNotContain("[Subscriptions_removed]");
            Seen(message.Body).ShouldContain("[Remaining_subscriptions]");
        }

        // The way the balance reads on screen: never a minus sign.
        [Theory]
        [InlineData(2, "[Remaining_subscriptions]", "2")]
        [InlineData(0, "[Remaining_subscriptions]", "0")]
        [InlineData(-1, "[Missing_subscriptions]", "1")]
        [InlineData(-3, "[Missing_subscriptions]", "3")]
        public void What_is_owed_reads_as_subscriptions_missing(int balance, string label, string value)
        {
            List<string> seen = Seen(Writer().RequestRejected(null, balance, "").Body);

            seen[seen.IndexOf(label) + 1].ShouldBe(value);
            seen.ShouldNotContain(x => x.Contains('-'));
        }

        [Fact]
        public void The_trainers_note_is_shown_as_it_was_typed()
        {
            EmailMessage message = Writer().SubscriptionsAdded(1, 1, "  <b>Τα λέμε</b>\nτην Τρίτη & μετά  ");

            message.Body.ShouldContain("<div>&lt;b&gt;Τα λέμε&lt;/b&gt;<br>\nτην Τρίτη &amp; μετά</div>");
        }

        [Theory]
        [InlineData("")]
        [InlineData("  \n ")]
        [InlineData(null)]
        public void A_blank_note_is_left_out(string? comment)
        {
            EmailMessage message = Writer().SubscriptionsAdded(1, 1, comment!);

            Seen(message.Body).ShouldNotContain("[Note_from_your_trainer]");
        }


        // ================================================================
        // Bookings
        // ================================================================

        private static TrainGroup Group(string title = "Pilates", int hour = 18, int minute = 0, int minutes = 60)
        {
            return new TrainGroup
            {
                Title = title,
                StartOn = new DateTime(2030, 1, 1, hour, minute, 0, DateTimeKind.Utc),
                Duration = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMinutes(minutes)
            };
        }

        private static TrainGroupDate Weekly(int id = 1, DayOfWeek day = DayOfWeek.Wednesday)
        {
            return new TrainGroupDate { Id = id, TrainGroupDateType = TrainGroupDateTypeEnum.DAY_OF_WEEK, RecurrenceDayOfWeek = day };
        }

        private static TrainGroupDate Monthly(int id = 1, int day = 20)
        {
            return new TrainGroupDate { Id = id, TrainGroupDateType = TrainGroupDateTypeEnum.DAY_OF_MONTH, RecurrenceDayOfMonth = day };
        }

        private static TrainGroupDate FixedDay(DateTime day, int id = 1)
        {
            return new TrainGroupDate { Id = id, TrainGroupDateType = TrainGroupDateTypeEnum.FIXED_DAY, FixedDay = day };
        }

        private static TrainGroupParticipant OneOff(TrainGroup group, TrainGroupDate date, DateTime day)
        {
            return new TrainGroupParticipant { TrainGroup = group, TrainGroupDate = date, TrainGroupDateId = date.Id, SelectedDate = day };
        }

        private static TrainGroupParticipant Recurring(TrainGroup group, TrainGroupDate date, DateTime? start, DateTime? end = null, params DateTime[] fullDates)
        {
            TrainGroupParticipant booking = new TrainGroupParticipant
            {
                TrainGroup = group,
                TrainGroupDate = date,
                TrainGroupDateId = date.Id,
                RecurringStartOnDate = start,
                RecurringEndOnDate = end
            };

            foreach (DateTime fullDate in fullDates)
                booking.TrainGroupParticipantUnavailableDates.Add(new TrainGroupParticipantUnavailableDate { UnavailableDate = fullDate });

            return booking;
        }

        // A fixed-day group is booked through its date, with no selected date of its own.
        private static TrainGroupParticipant OnFixedDay(TrainGroup group, DateTime day)
        {
            TrainGroupDate date = FixedDay(day);

            return new TrainGroupParticipant { TrainGroup = group, TrainGroupDate = date, TrainGroupDateId = date.Id };
        }

        // Everything a booking mail can say at once: full dates, a one-off the new booking took
        // in, a booking stopped from a later date, and the calendar files for all of it.
        [Fact]
        public void A_booking_mail_in_full()
        {
            TrainGroupDate wednesdays = Weekly(1, DayOfWeek.Wednesday);
            TrainGroupParticipant recurring = Recurring(Group(), wednesdays, Wednesday, null, new DateTime(2031, 3, 19), new DateTime(2031, 3, 12));
            TrainGroupParticipant oneOff = OneOff(Group("Fit & <Strong>", 7, 30, 45), Weekly(2, DayOfWeek.Friday), new DateTime(2031, 3, 7));
            TrainGroupParticipant absorbed = OneOff(Group(), wednesdays, new DateTime(2031, 3, 26));
            TrainGroupParticipant stopped = Recurring(Group("Yoga", 19, 0, 90), Monthly(3, 20), new DateTime(2031, 1, 20), new DateTime(2031, 4, 20));
            TrainGroupParticipant christmas = OnFixedDay(Group("Χριστουγεννιάτικη προπόνηση", 10, 0, 120), new DateTime(2031, 12, 24));

            EmailMessage message = Writer().Booking([recurring, oneOff], [absorbed, stopped, christmas], true, true);

            message.Subject.ShouldBe("[Booking_Confirmation]");
            message.StoredBody.ShouldBeNull();
            ApprovedFile.ShouldMatch(message.Body, "BookingMail");
        }

        // A booking stopped from a later date is neither: its sessions before that date stay on.
        [Theory]
        [InlineData(1, 0, 0, "[Booking_Confirmation]")]
        [InlineData(1, 1, 0, "[Booking_Confirmation]")]
        [InlineData(1, 0, 1, "[Booking_Confirmation]")]
        [InlineData(0, 1, 0, "[Booking_Cancellation]")]
        [InlineData(0, 1, 1, "[Booking_Cancellation]")]
        [InlineData(0, 0, 1, "[Booking_change]")]
        public void The_subject_is_a_confirmation_when_anything_was_booked(int added, int cancelled, int stopping, string subject)
        {
            EmailMessage message = Writer().Booking(
                Enumerable.Range(0, added).Select(x => Recurring(Group(), Weekly(), Wednesday)).ToList(),
                Enumerable.Range(0, cancelled).Select(x => OneOff(Group(), Weekly(2), Wednesday))
                    .Concat(Enumerable.Range(0, stopping).Select(x => Recurring(Group(), Weekly(3), Wednesday, Wednesday.AddDays(28))))
                    .ToList(),
                false, false);

            message.Subject.ShouldBe(subject);
            Seen(message.Body)[1].ShouldBe(subject);
        }

        // One or more of them, nothing for none (the old mail said "No bookings were added"), and
        // always in this order: what was booked, what stops, what was cancelled.
        [Theory]
        [InlineData(0, 1, 0, new[] { "[Cancelled_booking]" })]
        [InlineData(0, 2, 0, new[] { "[Cancelled_bookings]" })]
        [InlineData(1, 0, 0, new[] { "[New_booking]" })]
        [InlineData(2, 0, 0, new[] { "[New_bookings]" })]
        [InlineData(0, 0, 1, new[] { "[Stopping_booking]" })]
        [InlineData(0, 0, 2, new[] { "[Stopping_bookings]" })]
        [InlineData(2, 1, 0, new[] { "[New_bookings]", "[Cancelled_booking]" })]
        [InlineData(1, 2, 1, new[] { "[New_booking]", "[Stopping_booking]", "[Cancelled_bookings]" })]
        [InlineData(2, 1, 2, new[] { "[New_bookings]", "[Stopping_bookings]", "[Cancelled_booking]" })]
        public void A_section_is_named_for_how_many_it_holds(int added, int cancelled, int stopping, string[] titles)
        {
            // The stopped ones are given first, so the order in the mail is not the order given.
            EmailMessage message = Writer().Booking(
                Enumerable.Range(0, added).Select(x => OneOff(Group(), Weekly(), Wednesday)).ToList(),
                Enumerable.Range(0, stopping).Select(x => Recurring(Group(), Weekly(3), Wednesday, Wednesday.AddDays(28)))
                    .Concat(Enumerable.Range(0, cancelled).Select(x => OneOff(Group(), Weekly(2), Wednesday)))
                    .ToList(),
                false, false);

            List<string> seen = Seen(message.Body)
                .Where(x => x.StartsWith("[New_booking") || x.StartsWith("[Stopping_booking") || x.StartsWith("[Cancelled_booking"))
                .ToList();
            seen.ShouldBe(titles.ToList());
        }

        public static TheoryData<string, string, string> EveryDate
        {
            get
            {
                return new TheoryData<string, string, string>
                {
                    { "one-off", "Τετάρτη 5 Μαρτίου 2031 · 18:00–19:00", "Τετάρτη 5 Μαρτίου 2031 · 18:00–19:00" },
                    // Where it starts matters when it is booked; once cancelled, it is all gone.
                    { "weekly", "[Every_0: Τετάρτη] · 18:00–19:00 · [From_0: 5 Μαρτίου 2031]", "[Every_0: Τετάρτη] · 18:00–19:00" },
                    { "monthly", "[Every_0_of_the_month: 20] · 18:00–19:00 · [From_0: 5 Μαρτίου 2031]", "[Every_0_of_the_month: 20] · 18:00–19:00" },
                    { "fixed", "Τετάρτη 24 Δεκεμβρίου 2031 · 18:00–19:00", "Τετάρτη 24 Δεκεμβρίου 2031 · 18:00–19:00" },
                };
            }
        }

        private static TrainGroupParticipant BookingOf(string kind)
        {
            switch (kind)
            {
                case "one-off":
                    return OneOff(Group(), Weekly(), Wednesday);
                case "weekly":
                    return Recurring(Group(), Weekly(), Wednesday);
                case "monthly":
                    return Recurring(Group(), Monthly(), Wednesday);
                default:
                    return OnFixedDay(Group(), new DateTime(2031, 12, 24));
            }
        }

        [Theory]
        [MemberData(nameof(EveryDate))]
        public void A_booking_says_its_day_and_hour_or_how_it_repeats(string kind, string booked, string cancelled)
        {
            Seen(Writer().Booking([BookingOf(kind)], [], false, false).Body).ShouldContain(booked);
            Seen(Writer().Booking([], [BookingOf(kind)], false, false).Body).ShouldContain(cancelled);
        }

        // A recurring booking with no start of its own says nothing about one.
        [Fact]
        public void A_recurring_booking_with_no_start_says_no_from()
        {
            List<string> seen = Seen(Writer().Booking([Recurring(Group(), Weekly(), null)], [], false, false).Body);

            seen.ShouldContain("[Every_0: Τετάρτη] · 18:00–19:00");
        }

        // The hour the booking page shows: the group's start, and its end from how long it lasts.
        [Theory]
        [InlineData(18, 0, 60, "18:00–19:00")]
        [InlineData(7, 30, 45, "07:30–08:15")]
        [InlineData(23, 30, 60, "23:30–00:30")]
        [InlineData(9, 0, 0, "09:00")]
        public void The_hour_runs_from_the_start_to_the_end(int hour, int minute, int minutes, string expected)
        {
            List<string> seen = Seen(Writer().Booking([OneOff(Group("Pilates", hour, minute, minutes), Weekly(), Wednesday)], [], false, false).Body);

            seen.ShouldContain($"Τετάρτη 5 Μαρτίου 2031 · {expected}");
        }

        // The days a recurring booking starts with no place on, in order and once each.
        [Fact]
        public void Full_dates_are_listed_in_order_with_how_to_get_a_place_back()
        {
            TrainGroupParticipant booking = Recurring(Group(), Weekly(), Wednesday, null,
                new DateTime(2031, 3, 19), new DateTime(2031, 3, 12), new DateTime(2031, 3, 12, 10, 0, 0));

            List<string> seen = Seen(Writer().Booking([booking], [], false, false).Body);

            int at = seen.IndexOf("[Every_0: Τετάρτη] · 18:00–19:00 · [From_0: 5 Μαρτίου 2031]");
            seen.Skip(at + 1).Take(4).ShouldBe(
            [
                "[On_0_the_group_is_full_so_you_have_no_place_that_day: 12 Μαρτίου 2031]",
                "[On_0_the_group_is_full_so_you_have_no_place_that_day: 19 Μαρτίου 2031]",
                "[If_a_place_opens_up_you_can_rejoin_from_your_bookings]",
                "[My_bookings]"
            ]);
        }

        [Fact]
        public void No_full_dates_is_nothing_about_them()
        {
            string body = Writer().Booking([Recurring(Group(), Weekly(), Wednesday)], [], false, false).Body;

            body.ShouldNotContain("[On_0_the_group_is_full");
            body.ShouldNotContain("[If_a_place_opens_up");
        }

        // A one-off only holds a place on the day it is for.
        [Fact]
        public void A_one_off_has_no_notes()
        {
            TrainGroupParticipant oneOff = OneOff(Group(), Weekly(), Wednesday);
            oneOff.TrainGroupParticipantUnavailableDates.Add(new TrainGroupParticipantUnavailableDate { UnavailableDate = Wednesday });

            List<string> seen = Seen(Writer().Booking([oneOff], [], false, false).Body);

            seen[seen.IndexOf("Τετάρτη 5 Μαρτίου 2031 · 18:00–19:00") + 1].ShouldBe("[My_bookings]");
        }

        // Booking every Wednesday cancels the one-offs on Wednesdays from then on, so they do not
        // hold a second place. To the member they are not cancelled: the new booking has them.
        [Fact]
        public void A_one_off_the_new_booking_takes_in_is_part_of_it_and_not_cancelled()
        {
            TrainGroupDate wednesdays = Weekly(1);
            TrainGroupParticipant booking = Recurring(Group(), wednesdays, Wednesday);

            EmailMessage message = Writer().Booking(
                [booking],
                [OneOff(Group(), wednesdays, new DateTime(2031, 3, 19)), OneOff(Group(), wednesdays, Wednesday)],
                false, false);

            List<string> seen = Seen(message.Body);
            int at = seen.IndexOf("[Every_0: Τετάρτη] · 18:00–19:00 · [From_0: 5 Μαρτίου 2031]");
            seen.Skip(at + 1).Take(2).ShouldBe(
            [
                "[Your_one_off_booking_on_0_is_now_part_of_this_one: 5 Μαρτίου 2031]",
                "[Your_one_off_booking_on_0_is_now_part_of_this_one: 19 Μαρτίου 2031]"
            ]);
            seen.ShouldNotContain(x => x.StartsWith("[Cancelled_booking"));
        }

        public static TheoryData<string> OneOffsLeftOut
        {
            get
            {
                return new TheoryData<string> { "another day of the group", "before the booking starts", "beside another one-off" };
            }
        }

        [Theory]
        [MemberData(nameof(OneOffsLeftOut))]
        public void A_one_off_the_new_booking_does_not_take_in_is_cancelled(string which)
        {
            TrainGroupDate wednesdays = Weekly(1);
            TrainGroupParticipant booking = which == "beside another one-off"
                ? OneOff(Group(), wednesdays, new DateTime(2031, 3, 12))
                : Recurring(Group(), wednesdays, Wednesday);
            TrainGroupParticipant oneOff = which == "another day of the group"
                ? OneOff(Group(), Weekly(2), new DateTime(2031, 3, 12))
                : OneOff(Group(), wednesdays, which == "before the booking starts" ? new DateTime(2031, 2, 26) : new DateTime(2031, 3, 19));

            List<string> seen = Seen(Writer().Booking([booking], [oneOff], false, false).Body);

            seen.ShouldContain("[Cancelled_booking]");
            seen.ShouldNotContain(x => x.StartsWith("[Your_one_off_booking_on_0"));
        }

        // A booking with no start of its own starts when it was made.
        [Fact]
        public void A_booking_with_no_start_takes_in_the_one_offs_from_when_it_was_made()
        {
            TrainGroupDate wednesdays = Weekly(1);
            TrainGroupParticipant booking = Recurring(Group(), wednesdays, null);
            booking.CreatedOn = new DateTime(2031, 3, 10, 9, 0, 0);

            List<string> seen = Seen(Writer().Booking(
                [booking],
                [OneOff(Group(), wednesdays, new DateTime(2031, 3, 5)), OneOff(Group(), wednesdays, new DateTime(2031, 3, 12))],
                false, false).Body);

            seen.ShouldContain("[Your_one_off_booking_on_0_is_now_part_of_this_one: 12 Μαρτίου 2031]");
            seen.ShouldContain("[Cancelled_booking]");
            seen.ShouldContain("Τετάρτη 5 Μαρτίου 2031 · 18:00–19:00");
        }

        // Stopped from a later date, the sessions before it are still on: the lab mail called it
        // a cancelled booking, under the subject of a cancellation.
        [Fact]
        public void A_booking_stopped_from_a_later_date_says_from_when()
        {
            TrainGroupParticipant stopped = Recurring(Group(), Weekly(), Wednesday, new DateTime(2031, 4, 2));

            EmailMessage message = Writer().Booking([], [stopped], false, false);
            List<string> seen = Seen(message.Body);

            message.Subject.ShouldBe("[Booking_change]");
            seen.ShouldContain("[Stopping_booking]");
            seen.ShouldContain("[Stops_from_0_The_sessions_before_that_date_stay_booked: 2 Απριλίου 2031]");
            message.Body.ShouldNotContain("[Cancelled_booking");
            message.Body.ShouldNotContain("[Booking_Cancellation]");
        }

        public static TheoryData<string> SimplyCancelled
        {
            get
            {
                return new TheoryData<string> { "no end", "stopped on its first day", "stopped before its first day", "a one-off", "a fixed day" };
            }
        }

        [Theory]
        [MemberData(nameof(SimplyCancelled))]
        public void A_booking_stopped_before_it_began_is_simply_cancelled(string which)
        {
            TrainGroupParticipant booking = which switch
            {
                "no end" => Recurring(Group(), Weekly(), Wednesday),
                "stopped on its first day" => Recurring(Group(), Weekly(), Wednesday, Wednesday.AddHours(20)),
                "stopped before its first day" => Recurring(Group(), Weekly(), Wednesday, Wednesday.AddDays(-7)),
                "a one-off" => OneOff(Group(), Weekly(), Wednesday),
                _ => OnFixedDay(Group(), Wednesday)
            };

            // An end means nothing to a booking for one day.
            if (which is "a one-off" or "a fixed day")
                booking.RecurringEndOnDate = Wednesday.AddDays(7);

            EmailMessage message = Writer().Booking([], [booking], false, false);

            message.Subject.ShouldBe("[Booking_Cancellation]");
            message.Body.ShouldContain("[Cancelled_booking]");
            message.Body.ShouldNotContain("[Stopping_booking");
            message.Body.ShouldNotContain("[Stops_from_0");
        }

        [Fact]
        public void A_booking_with_no_start_is_stopped_from_when_it_was_made()
        {
            TrainGroupParticipant early = Recurring(Group(), Weekly(), null, new DateTime(2031, 3, 1));
            early.CreatedOn = new DateTime(2031, 3, 1, 9, 0, 0);
            TrainGroupParticipant later = Recurring(Group(), Weekly(), null, new DateTime(2031, 3, 8));
            later.CreatedOn = new DateTime(2031, 3, 1, 9, 0, 0);

            Writer().Booking([], [early], false, false).Body.ShouldNotContain("[Stops_from_0");
            Writer().Booking([], [later], false, false).Body.ShouldContain("[Stops_from_0_The_sessions_before_that_date_stay_booked: 8 Μαρτίου 2031]");
        }

        [Theory]
        [InlineData(false, false, false, false)]
        [InlineData(true, false, true, false)]
        [InlineData(false, true, false, true)]
        [InlineData(true, true, true, true)]
        public void The_calendar_is_explained_only_for_the_files_there_are(bool hasAddFiles, bool hasCancelFiles, bool explainsAdding, bool explainsRemoving)
        {
            List<string> seen = Seen(Writer().Booking([OneOff(Group(), Weekly(), Wednesday)], [], hasAddFiles, hasCancelFiles).Body);

            seen.Contains("[In_your_calendar]").ShouldBe(explainsAdding || explainsRemoving);
            seen.Contains("[The_attached_ics_files_bring_these_changes_into_your_calendar]").ShouldBe(explainsAdding || explainsRemoving);
            seen.Contains("[Open_each_file_that_starts_with_add_it_adds_or_updates_the_session]").ShouldBe(explainsAdding);
            seen.Contains("[Open_each_file_that_starts_with_cancel_it_takes_off_what_no_longer_applies]").ShouldBe(explainsRemoving);
        }

        [Fact]
        public void The_button_opens_the_members_own_bookings()
        {
            EmailMessage message = Writer().Booking([], [OneOff(Group(), Weekly(), Wednesday)], false, false);

            Links(message.Body).ShouldBe(["https://gym.test/appointment?tab=my-bookings"]);
        }

        [Fact]
        public void A_groups_name_reads_as_it_is_called()
        {
            string body = Writer().Booking([OneOff(Group("Fit & <Strong>"), Weekly(), Wednesday)], [], false, false).Body;

            body.ShouldContain("Fit &amp; &lt;Strong&gt;");
            body.ShouldNotContain("<Strong>", Case.Sensitive);
        }


        // ================================================================
        // Password reset
        // ================================================================

        private const string ResetLink = "https://gym.test/reset-password?email=maria%40gym.test&token=abc+def";

        [Fact]
        public void The_reset_mail_has_the_link_on_its_button_and_written_out()
        {
            EmailMessage message = Writer().PasswordReset(ResetLink);

            message.Subject.ShouldBe("[Reset_your_password]");
            Seen(message.Body).ShouldBe(
            [
                "RosaCoreLab",
                "[Reset_your_password]",
                "[Email_greeting]",
                "[We_received_a_request_to_reset_your_password]",
                "[Choose_a_new_password]",
                "[The_link_works_for_24_hours]",
                "[If_the_button_does_not_work_open_this_link]",
                ResetLink,
                "[If_you_did_not_ask_for_this_ignore_this_email]",
                "[Email_sign_off]",
                "RosaCoreLab"
            ]);
            Links(message.Body).ShouldBe([ResetLink, ResetLink]);
            message.Body.ShouldContain("href=\"https://gym.test/reset-password?email=maria%40gym.test&amp;token=abc+def\"");
        }

        // Staff read the Emails page, and the link chooses a new password for whoever holds it.
        [Fact]
        public void The_copy_kept_has_no_link()
        {
            EmailMessage message = Writer().PasswordReset(ResetLink);

            message.StoredBody.ShouldNotBeNull();
            message.StoredBody.ShouldNotContain("token");
            Links(message.StoredBody).ShouldBeEmpty();
            Seen(message.StoredBody).ShouldBe(
            [
                "RosaCoreLab",
                "[Reset_your_password]",
                "[Email_greeting]",
                "[We_received_a_request_to_reset_your_password]",
                "[The_link_is_in_the_email_only]",
                "[The_link_works_for_24_hours]",
                "[If_you_did_not_ask_for_this_ignore_this_email]",
                "[Email_sign_off]",
                "RosaCoreLab"
            ]);
        }


        // ================================================================
        // The gym's own
        // ================================================================

        // It brings its own greeting and its own name at the end; a second of either would read
        // as a mistake.
        [Fact]
        public void A_mail_from_the_gym_is_framed_and_otherwise_left_as_written()
        {
            EmailMessage message = Writer().FromTheGym("Νέο ωράριο & αργίες", "<p>Γεια σε <b>όλους</b></p>");

            message.Subject.ShouldBe("Νέο ωράριο & αργίες");
            message.StoredBody.ShouldBeNull();
            message.Body.ShouldContain("<p>Γεια σε <b>όλους</b></p>");
            message.Body.ShouldContain("<title>Νέο ωράριο &amp; αργίες</title>");
            Seen(message.Body).ShouldBe(["RosaCoreLab", "Γεια σε", "όλους"]);
        }

        // Nothing is asked of the translations, so the request's language does not come into it.
        [Fact]
        public void A_mail_from_the_gym_needs_no_translations()
        {
            _localizer = new BrokenLocalizer();

            Should.NotThrow(() => Writer().FromTheGym("Θέμα", "<p>Κείμενο</p>"));
        }
    }
}
