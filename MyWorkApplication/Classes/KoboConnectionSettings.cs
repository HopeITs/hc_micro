using System;
using System.IO;

namespace MyWorkApplication.Classes
{
    internal sealed class KoboConnectionSettings
    {
        public string ServerUrl { get; private set; }
        public string Token { get; private set; }

        public static KoboConnectionSettings Load()
        {
            return LoadFile(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"connections_new.txt.aes"));
        }

        public static KoboConnectionSettings LoadFile(string path)
        {
            string content;
            try { content = Encryption.ReadConnectionFile(path); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.Cryptography.CryptographicException)
            {
                throw new InvalidOperationException("تعذر قراءة إعدادات كوبو. يرجى مراجعة فريق IT للتحقق من ملف connections_new.txt.aes بجانب البرنامج.");
            }
            return Parse(content);
        }

        public static KoboConnectionSettings Parse(string content)
        {
            string server = ReadValue(content,"KoboServerUrl");
            string token = ReadValue(content,"KoboToken");
            Uri uri;
            if (!Uri.TryCreate(server,UriKind.Absolute,out uri) || uri.Scheme != Uri.UriSchemeHttps ||
                !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
                throw new InvalidOperationException("رابط كوبو في ملف الإعدادات غير صالح. يجب استخدام رابط HTTPS صحيح.");
            foreach (char character in token)
                if (char.IsWhiteSpace(character) || char.IsControl(character))
                    throw new InvalidOperationException("رمز الدخول إلى كوبو في ملف الإعدادات غير صالح. يرجى مراجعة فريق IT.");
            return new KoboConnectionSettings { ServerUrl=server.TrimEnd('/'), Token=token };
        }

        private static string ReadValue(string content, string name)
        {
            string found = null;
            using (StringReader reader = new StringReader(content ?? ""))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    int delimiter = line.IndexOf(';');
                    if (delimiter < 0 || !string.Equals(line.Substring(0,delimiter).Trim(),"["+name+"]",StringComparison.Ordinal)) continue;
                    if (found != null) throw new InvalidOperationException("يوجد إعداد كوبو مكرر في ملف connections_new.txt.aes. يرجى مراجعة فريق IT.");
                    found = line.Substring(delimiter+1).Trim();
                }
            }
            if (string.IsNullOrWhiteSpace(found))
                throw new InvalidOperationException("إعدادات كوبو غير مكتملة. يرجى استخدام ملف connections_new.txt.aes المحدث من فريق IT.");
            return found;
        }
    }
}
