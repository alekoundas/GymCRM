using System.Net;
using System.Text;

namespace Business.Services.Email
{
    // How every mail from the app looks: the gym's name at the top, then a white card with the
    // message in it. Written the way mail programs want it, with tables and inline styles:
    // Gmail drops a <style> block for some readers, and Outlook knows nothing of flexbox.
    //
    // Whatever is put in goes in as text and is escaped here, so a group called "Fit & <Strong>"
    // reads as it is called. The one exception is Html, for a body the gym wrote itself.
    public sealed class EmailLayout
    {
        private const string Font = "-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Helvetica,Arial,sans-serif";

        private const string Ink = "#1f2933";
        private const string Strong = "#102a43";
        private const string Muted = "#616e7c";
        private const string Line = "#e4e7eb";
        private const string Page = "#f4f5f7";
        private const string Tint = "#f5f7fa";
        private const string Action = "#2563eb";

        private readonly StringBuilder _content = new StringBuilder();

        public EmailLayout Heading(string text)
        {
            _content.Append($"<h1 style=\"margin:0 0 20px;font-family:{Font};font-size:22px;line-height:1.3;font-weight:bold;color:{Strong};\">{Text(text)}</h1>\n");
            return this;
        }

        public EmailLayout Paragraph(string text)
        {
            _content.Append($"<p style=\"margin:0 0 16px;\">{Text(text)}</p>\n");
            return this;
        }

        public EmailLayout Section(string title)
        {
            _content.Append($"<h2 style=\"margin:24px 0 8px;font-family:{Font};font-size:17px;line-height:1.4;font-weight:bold;color:{Strong};\">{Text(title)}</h2>\n");
            return this;
        }

        // Numbers and names as a label beside each, one row each. A number in a sentence would
        // need the noun to agree with it, which Greek gets wrong as easily as English.
        public EmailLayout Details(IEnumerable<(string Label, string Value)> rows)
        {
            _content.Append($"<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" style=\"margin:0 0 16px;border-collapse:collapse;border-top:1px solid {Line};\">\n");

            foreach ((string label, string value) in rows)
            {
                _content.Append("<tr>\n");
                _content.Append($"<td style=\"padding:8px 12px 8px 0;border-bottom:1px solid {Line};font-family:{Font};font-size:15px;color:{Muted};\">{Text(label)}</td>\n");
                _content.Append($"<td align=\"right\" style=\"padding:8px 0;border-bottom:1px solid {Line};font-family:{Font};font-size:15px;font-weight:bold;color:{Strong};\">{Text(value)}</td>\n");
                _content.Append("</tr>\n");
            }

            _content.Append("</table>\n");
            return this;
        }

        // Somebody's own words, such as the administrator's comment, set apart from the gym's.
        public EmailLayout Note(string label, string text)
        {
            _content.Append($"<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" style=\"margin:0 0 16px;\">\n<tr>\n");
            _content.Append($"<td style=\"padding:12px 16px;background-color:{Tint};border:1px solid {Line};border-radius:6px;font-family:{Font};font-size:15px;line-height:1.5;color:{Ink};\">\n");
            _content.Append($"<div style=\"margin:0 0 4px;font-size:13px;color:{Muted};\">{Text(label)}</div>\n");
            _content.Append($"<div>{Text(text)}</div>\n");
            _content.Append("</td>\n</tr>\n</table>\n");
            return this;
        }

        // One booking: what it is, when it is, and anything worth knowing about it underneath.
        public EmailLayout Item(string title, string when, IEnumerable<string> notes)
        {
            _content.Append($"<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" style=\"margin:0 0 12px;\">\n<tr>\n");
            _content.Append($"<td style=\"padding:12px 16px;border:1px solid {Line};border-radius:6px;font-family:{Font};font-size:15px;line-height:1.5;color:{Ink};\">\n");
            _content.Append($"<div style=\"font-weight:bold;color:{Strong};\">{Text(title)}</div>\n");
            _content.Append($"<div>{Text(when)}</div>\n");

            foreach (string note in notes)
                _content.Append($"<div style=\"margin-top:6px;font-size:14px;color:{Muted};\">{Text(note)}</div>\n");

            _content.Append("</td>\n</tr>\n</table>\n");
            return this;
        }

        public EmailLayout Button(string label, string url)
        {
            _content.Append("<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" style=\"margin:8px 0 24px;\">\n<tr>\n");
            _content.Append($"<td style=\"border-radius:6px;background-color:{Action};\">\n");
            _content.Append($"<a href=\"{Text(url)}\" target=\"_blank\" style=\"display:inline-block;padding:12px 24px;font-family:{Font};font-size:16px;font-weight:bold;line-height:1.2;color:#ffffff;text-decoration:none;border-radius:6px;\">{Text(label)}</a>\n");
            _content.Append("</td>\n</tr>\n</table>\n");
            return this;
        }

        // The address in full, for a mail program that shows no button.
        public EmailLayout Link(string label, string url)
        {
            _content.Append($"<p style=\"margin:0 0 16px;font-size:14px;color:{Muted};\">{Text(label)}<br>\n<a href=\"{Text(url)}\" target=\"_blank\" style=\"color:{Action};word-break:break-all;\">{Text(url)}</a></p>\n");
            return this;
        }

        // A body the gym wrote itself, as it wrote it.
        public EmailLayout Html(string html)
        {
            _content.Append(html).Append('\n');
            return this;
        }

        public EmailLayout SignOff(string closing, string gymName)
        {
            string name = string.IsNullOrWhiteSpace(gymName) ? string.Empty : $"<br>\n<strong>{Text(gymName)}</strong>";
            _content.Append($"<p style=\"margin:24px 0 0;\">{Text(closing)}{name}</p>\n");
            return this;
        }

        // The whole mail. The title is what a mail program shows when it has nothing else to go on.
        public string Render(string title, string gymName)
        {
            StringBuilder html = new StringBuilder();

            html.Append("<!DOCTYPE html>\n");
            html.Append("<html lang=\"el\">\n<head>\n");
            html.Append("<meta charset=\"utf-8\">\n");
            html.Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n");
            html.Append("<meta name=\"color-scheme\" content=\"light\">\n");
            html.Append($"<title>{Text(title)}</title>\n");
            html.Append("</head>\n");
            html.Append($"<body style=\"margin:0;padding:0;background-color:{Page};\">\n");
            html.Append($"<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" style=\"background-color:{Page};\">\n<tr>\n");
            html.Append("<td align=\"center\" style=\"padding:24px 12px;\">\n");
            html.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" style=\"max-width:600px;\">\n");

            if (!string.IsNullOrWhiteSpace(gymName))
                html.Append($"<tr>\n<td style=\"padding:0 4px 14px;font-family:{Font};font-size:20px;font-weight:bold;letter-spacing:0.5px;color:{Strong};\">{Text(gymName)}</td>\n</tr>\n");

            html.Append("<tr>\n");
            html.Append($"<td style=\"background-color:#ffffff;border:1px solid {Line};border-radius:8px;padding:28px 24px;font-family:{Font};font-size:16px;line-height:1.6;color:{Ink};\">\n");
            html.Append(_content);
            html.Append("</td>\n</tr>\n");
            html.Append("</table>\n</td>\n</tr>\n</table>\n");
            html.Append("</body>\n</html>\n");

            return html.ToString();
        }

        // Escaped, with each line break kept as one.
        private static string Text(string text)
        {
            return WebUtility.HtmlEncode(text ?? string.Empty)
                .ReplaceLineEndings("\n")
                .Replace("\n", "<br>\n");
        }
    }
}
