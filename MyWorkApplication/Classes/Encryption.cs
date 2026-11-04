using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Cryptography;
using System.Text;

namespace MyWorkApplication.Classes
{
    static class Encryption
    {
        private static string password = "5tCzcEL2wS";
        public static string DecryptedData = "";
        private static byte[] entropy = Encoding.Unicode.GetBytes("YZbtvE5nW679sCUFYGxH");
        private static readonly string fileName = @"connections_new.txt";

        [DllImport("KERNEL32.DLL", EntryPoint = "RtlZeroMemory")]
        public static extern bool ZeroMemory(IntPtr Destination, int Length);
        public static byte[] GenerateSalt()
        {
            byte[] data = new byte[32];
            using (RNGCryptoServiceProvider rgnCryptoServiceProvider = new RNGCryptoServiceProvider())
            {
                rgnCryptoServiceProvider.GetBytes(data);
            }
            return data;
        }

        public static void FileEncrypt()
        {
            WriteConnectionFile(fileName,fileName+".aes");
        }

        public static void FileDecrypt()
        {
            string input = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,fileName+".aes");
            string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Micro Projects","IncData");
            Directory.CreateDirectory(directory);
            string copy = Path.Combine(directory,fileName+".aes");
            File.Copy(input,copy,true);
            DecryptedData = ReadConnectionFile(copy);
        }

        public static void DecryptCredentials(string datalocation)
        {

            Program.ConnectionString = "";
            if (DecryptedData == "") FileDecrypt();

            int Name_start = DecryptedData.IndexOf(datalocation);
            int Connection_Start = DecryptedData.IndexOf(';', Name_start) + 1;
            int length = DecryptedData.IndexOf("\n", Connection_Start) - Connection_Start - 1;
            //***************************************//
            int RemotelyPassword_start = DecryptedData.IndexOf("RemotelyPassword");
            int RemotelyPassword_Connection_Start = DecryptedData.IndexOf(';', RemotelyPassword_start) + 1;
            int RemotelyPassword_length = DecryptedData.IndexOf("\n", RemotelyPassword_Connection_Start) - RemotelyPassword_Connection_Start - 1;
            //*******************************//
            int RemotelyUser_start = DecryptedData.IndexOf("RemotelyUser");
            int RemotelyUser_Connection_Start = DecryptedData.IndexOf(';', RemotelyUser_start) + 1;
            int RemotelyUser_length = DecryptedData.IndexOf("\n", RemotelyUser_Connection_Start) - RemotelyUser_Connection_Start - 1;
            //*******************************//
            int RemotelyName_start = DecryptedData.IndexOf("RemotelyName");
            int RemotelyName_Connection_Start = DecryptedData.IndexOf(';', RemotelyName_start) + 1;
            int RemotelyName_length = DecryptedData.IndexOf("\n", RemotelyName_Connection_Start) - RemotelyName_Connection_Start - 1;
            //*******************************//
            int OnlineserversName_start = DecryptedData.IndexOf("OnlineserversName");
            int OnlineserversName_Connection_Start = DecryptedData.IndexOf(';', OnlineserversName_start) + 1;
            int OnlineserversName_length = DecryptedData.IndexOf("\n", OnlineserversName_Connection_Start) - OnlineserversName_Connection_Start - 1;
            //*******************************//
            int OnlineserversPassword_start = DecryptedData.IndexOf("OnlineserversPassword");
            int OnlineserversPassword_Connection_Start = DecryptedData.IndexOf(';', OnlineserversPassword_start) + 1;
            int OnlineserversPassword_length = DecryptedData.IndexOf("\n", OnlineserversPassword_Connection_Start) - OnlineserversPassword_Connection_Start - 1;
            //*******************************//
            int OfflineserversName_start = DecryptedData.IndexOf("OfflineserversName");
            int OfflineserversName_Connection_Start = DecryptedData.IndexOf(';', OfflineserversName_start) + 1;
            int OfflineserversName_length = DecryptedData.IndexOf("\n", OfflineserversName_Connection_Start) - OfflineserversName_Connection_Start - 1;
            //*******************************//
            int OfflineserversPassword_start = DecryptedData.IndexOf("OfflineserversPassword");
            int OfflineserversPassword_Connection_Start = DecryptedData.IndexOf(';', OfflineserversPassword_start) + 1;
            int OfflineserversPassword_length = DecryptedData.IndexOf("\n", OfflineserversPassword_Connection_Start) - OfflineserversPassword_Connection_Start - 1;
            //*******************************//
            int RemoteRoot_start = DecryptedData.IndexOf("RemoteRoot");
            int RemoteRoot_Connection_Start = DecryptedData.IndexOf(';', RemoteRoot_start) + 1;
            int RemoteRoot_length = DecryptedData.IndexOf("\n", RemoteRoot_Connection_Start) - RemoteRoot_Connection_Start - 1;
            //*******************************//
            int OfflineRoot_start = DecryptedData.IndexOf("OfflineRoot");
            int OfflineRoot_Connection_Start = DecryptedData.IndexOf(';', OfflineRoot_start) + 1;
            int OfflineRoot_length = DecryptedData.IndexOf("\n", OfflineRoot_Connection_Start) - OfflineRoot_Connection_Start - 1;
            //*******************************//
            int OnlineRoot_start = DecryptedData.IndexOf("OnlineRoot");
            int OnlineRoot_Connection_Start = DecryptedData.IndexOf(';', OnlineRoot_start) + 1;
            int OnlineRoot_length = DecryptedData.IndexOf("\n", OnlineRoot_Connection_Start) - OnlineRoot_Connection_Start - 1;

            Program.ConnectionString = DecryptedData.Substring(Connection_Start, length);

            //Program.RemotelyCredentials = new Tuple<string, string, string>(DecryptedData.Substring(RemotelyName_Connection_Start, RemotelyName_length), DecryptedData.Substring(RemotelyUser_Connection_Start, RemotelyUser_length), DecryptedData.Substring(RemotelyPassword_Connection_Start, RemotelyPassword_length));
            //Program.OnlineserversCredentials = new Tuple<string, string>(DecryptedData.Substring(OnlineserversName_Connection_Start, OnlineserversName_length), DecryptedData.Substring(OnlineserversPassword_Connection_Start, OnlineserversPassword_length));
            //Program.OfflineserversCredentials = new Tuple<string, string>(DecryptedData.Substring(OfflineserversName_Connection_Start, OfflineserversName_length), DecryptedData.Substring(OfflineserversPassword_Connection_Start, OfflineserversPassword_length));
            //Program.OfflineRoot = DecryptedData.Substring(OfflineRoot_Connection_Start, OfflineRoot_length);
            //Program.RemoteRoot = DecryptedData.Substring(RemoteRoot_Connection_Start, RemoteRoot_length);
            //Program.OnlineRoot = DecryptedData.Substring(OnlineRoot_Connection_Start, OnlineRoot_length); 
        }

        // Same salt/KDF/cipher format as existing connection files. Never mutate the shared password:
        // login and later Kobo syncs both need to decrypt it in the same process.
        private static RijndaelManaged ConnectionCipher(byte[] salt)
        {
            RijndaelManaged aes = new RijndaelManaged();
            aes.KeySize = 256;
            aes.BlockSize = 128;
            aes.Padding = PaddingMode.PKCS7;
            aes.Mode = CipherMode.CFB;
            using (Rfc2898DeriveBytes key = new Rfc2898DeriveBytes(Encoding.UTF8.GetBytes(password),salt,50000))
            {
                aes.Key = key.GetBytes(32);
                aes.IV = key.GetBytes(16);
            }
            return aes;
        }

        public static string ReadConnectionFile(string path)
        {
            using (FileStream file = File.OpenRead(path))
            {
                byte[] salt = new byte[32];
                if (file.Read(salt,0,salt.Length) != salt.Length) throw new CryptographicException("Invalid encrypted connection file.");
                using (RijndaelManaged aes = ConnectionCipher(salt))
                using (CryptoStream crypto = new CryptoStream(file,aes.CreateDecryptor(),CryptoStreamMode.Read))
                using (StreamReader reader = new StreamReader(crypto,Encoding.UTF8,true))
                    return reader.ReadToEnd();
            }
        }

        public static void WriteConnectionFile(string input, string output)
        {
            byte[] salt = GenerateSalt();
            using (RijndaelManaged aes = ConnectionCipher(salt))
            using (FileStream file = new FileStream(output,FileMode.Create,FileAccess.Write))
            {
                file.Write(salt,0,salt.Length);
                using (CryptoStream crypto = new CryptoStream(file,aes.CreateEncryptor(),CryptoStreamMode.Write))
                using (FileStream plain = File.OpenRead(input)) plain.CopyTo(crypto);
            }
        }

        public static string EncryptString(SecureString input)
        {
            byte[] encryptedData = ProtectedData.Protect(Encoding.Unicode.GetBytes(ToInsecureString(input)), entropy, DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(encryptedData);
        }

        public static SecureString DecryptString(string encryptedData)
        {
            try
            {
                byte[] decryptedData = ProtectedData.Unprotect(Convert.FromBase64String(encryptedData), entropy, DataProtectionScope.CurrentUser);
                return ToSecureString(Encoding.Unicode.GetString(decryptedData));
            }
            catch
            {
                return new SecureString();
            }
        }

        public static SecureString ToSecureString(string input)
        {
            SecureString secure = new SecureString();
            foreach (char c in input)
            {
                secure.AppendChar(c);
            }
            secure.MakeReadOnly();
            return secure;
        }

        public static string ToInsecureString(SecureString input)
        {
            string returnValue = string.Empty;
            IntPtr ptr = System.Runtime.InteropServices.Marshal.SecureStringToBSTR(input);
            try
            {
                returnValue = System.Runtime.InteropServices.Marshal.PtrToStringBSTR(ptr);
            }
            finally
            {
                System.Runtime.InteropServices.Marshal.ZeroFreeBSTR(ptr);
            }
            return returnValue;
        }

    }
}
