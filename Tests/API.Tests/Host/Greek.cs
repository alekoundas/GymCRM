namespace API.Tests.Host
{
    /// <summary>
    /// What a mail says. Every mail is in Greek, whatever the language of the request that sent it:
    /// the member reads it, not whoever clicked.
    /// </summary>
    internal static class Greek
    {
        public static string Of(string key)
        {
            return Language.Text("el", key);
        }
    }
}
