using Business.Services.Email;
using Tests.Shared;

namespace Business.Tests.Services.Email
{
    /// <summary>
    /// How a mail looks, whoever writes it: the gym's name, a white card, and text that reads as
    /// it was given whatever is in it.
    /// </summary>
    public sealed class EmailLayoutTests
    {
        private const string Awkward = "Fit & <Strong> \"Club\"";

        private const string Escaped = "Fit &amp; &lt;Strong&gt; &quot;Club&quot;";

        // Every piece once, as a mail program gets it.
        [Fact]
        public void A_mail_with_every_piece_in_it()
        {
            string html = new EmailLayout()
                .Heading("Heading")
                .Paragraph("A paragraph,\nover two lines.")
                .Section("Section")
                .Details([("Label", "Value"), ("Second label", "2")])
                .Note("Note from", "What they wrote.")
                .Item("Group", "Wednesday · 18:00–19:00", ["A note", "Another note"])
                .Item("Group without notes", "Friday", [])
                .Button("Button", "https://gym.test/page?a=1&b=2")
                .Link("If the button does not work:", "https://gym.test/page?a=1&b=2")
                .Html("<p>The gym's <b>own</b> html.</p>")
                .SignOff("Best wishes,", "RosaCoreLab")
                .Render("Title", "RosaCoreLab");

            ApprovedFile.ShouldMatch(html, "EmailLayout");
        }

        [Fact]
        public void Whatever_is_put_in_is_escaped()
        {
            string html = new EmailLayout()
                .Heading(Awkward)
                .Paragraph(Awkward)
                .Section(Awkward)
                .Details([(Awkward, Awkward)])
                .Note(Awkward, Awkward)
                .Item(Awkward, Awkward, [Awkward])
                .Button(Awkward, Awkward)
                .Link(Awkward, Awkward)
                .SignOff(Awkward, Awkward)
                .Render(Awkward, Awkward);

            html.ShouldNotContain("<Strong>", Case.Sensitive);
            html.ShouldNotContain("\"Club\"");

            // Heading, paragraph, section, two in the row, two in the note, three in the item, the
            // button's address and label, the link's label, address and text, the sign-off's two,
            // the title and the name at the top.
            html.Split(Escaped).Length.ShouldBe(19 + 1);
        }

        // A body the gym wrote is the one thing that goes in as it is.
        [Fact]
        public void The_gyms_own_html_goes_in_as_it_is()
        {
            string html = new EmailLayout().Html("<p>A <Strong>bold</Strong> word</p>").Render("Title", "Gym");

            html.ShouldContain("<p>A <Strong>bold</Strong> word</p>");
        }

        [Theory]
        [InlineData("one\ntwo")]
        [InlineData("one\r\ntwo")]
        [InlineData("one\rtwo")]
        public void Each_line_break_is_kept_as_one(string text)
        {
            string html = new EmailLayout().Paragraph(text).Render("Title", "Gym");

            html.ShouldContain("<p style=\"margin:0 0 16px;\">one<br>\ntwo</p>");
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void A_gym_with_no_name_has_no_line_for_it(string name)
        {
            string html = new EmailLayout().SignOff("Best wishes,", name).Render("Title", name);

            html.ShouldContain("<p style=\"margin:24px 0 0;\">Best wishes,</p>");
            html.ShouldNotContain("letter-spacing");
            html.ShouldNotContain("<strong>");
        }

        // So that a mail program which reads mail aloud, or breaks words at the end of a line, does it in Greek.
        [Fact]
        public void A_mail_is_greek_to_its_reader()
        {
            string html = new EmailLayout().Render("Title", "Gym");

            html.ShouldStartWith("<!DOCTYPE html>\n<html lang=\"el\">");
            html.ShouldContain("<meta charset=\"utf-8\">");
        }
    }
}
