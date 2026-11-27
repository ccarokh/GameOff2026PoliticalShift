using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Savegames
{

    /**
     * EncryptedSavegameService is responsible for managing encrypted savegame data
     * within a game. It uses AES encryption and interacts with the file system to
     * securely store and retrieve data by encrypting before saving and decrypting when
     * loading. It allows setting a custom pass phrase for encryption through the
     * SetPassPhrase method.
     */
    public class EncryptedSavegameService : SavegameService
    {
        private string s_PassPhrase = "SecurePassword1234567890";

        private static string s_FileExtension = ".sav";

        #region Public
        public override void DeleteSavegameData(string filename)
        {
            string filePath = Path.Combine(Application.persistentDataPath, filename + s_FileExtension);

            if (!File.Exists(filePath))
            {
                return;
            }

            File.Delete(filePath);
        }

        /// <summary>
        ///     Reads a file and tries to decrypt it using the pass phrase.
        /// </summary>
        /// <returns>null if the file does not exist, otherwise the decrypted data. </returns>
        public override string ReadSavegameData( string filename )
        {
            byte[] dataBytes = ReadDataFromFile( filename );

            if ( dataBytes == null )
            {
                return null;
            }

            string data = Decrypt( dataBytes );

            return data;
        }

        /// <summary>
        ///     Sets the secret key.
        /// </summary>
        public void SetPassPhrase( string passPhrase )
        {
            s_PassPhrase = passPhrase;
        }

        /// <summary>
        ///     Writes a file by first encrypting the given string using the pass phrase and then storing it in the file.
        /// </summary>
        public override void WriteSavegameData( string data, string filename )
        {
            byte[] dataBytes = Encrypt( data );

            WriteDataToFile( dataBytes, filename );
        }

        #endregion

        #region Private

        private string Decrypt( byte[] dataBytes )
        {
            using AesCryptoServiceProvider aes = new AesCryptoServiceProvider
            {
                Key = GetKeyFromPassword(), Mode = CipherMode.CBC, Padding = PaddingMode.None
            };

            using ( MemoryStream memoryStream = new MemoryStream( dataBytes ) )
            {
                // Read the first 16 bytes which is the IV.
                byte[] iv = new byte[16];
                memoryStream.Read( iv, 0, 16 );
                aes.IV = iv;

                using ( ICryptoTransform decryptor = aes.CreateDecryptor() )
                {
                    using ( CryptoStream cryptoStream = new CryptoStream( memoryStream, decryptor, CryptoStreamMode.Read ) )
                    {
                        using ( StreamReader sr = new StreamReader( cryptoStream ) )
                        {
                            return sr.ReadToEnd();
                        }
                    }
                }
            }
        }

        private byte[] Encrypt( string data )
        {
            using AesCryptoServiceProvider aes = new AesCryptoServiceProvider
            {
                Key = GetKeyFromPassword(), Mode = CipherMode.CBC, Padding = PaddingMode.None
            };

            aes.GenerateIV();

            byte[] iv = aes.IV;

            byte[] dataBytes = Encoding.UTF8.GetBytes( data );

            if ( dataBytes.Length % 16 != 0 )
            {
                int paddingLength = 16 - dataBytes.Length % 16;

                Array.Resize( ref dataBytes, dataBytes.Length + paddingLength );
            }

            using ICryptoTransform encrypter = aes.CreateEncryptor( aes.Key, iv );

            using ( MemoryStream cipherStream = new MemoryStream() )
            {
                using ( CryptoStream tCryptoStream = new CryptoStream(
                           cipherStream,
                           encrypter,
                           CryptoStreamMode.Write ) )
                {
                    using ( BinaryWriter tBinaryWriter = new BinaryWriter( tCryptoStream ) )
                    {
                        cipherStream.Write( iv );

                        tBinaryWriter.Write( dataBytes );

                        tCryptoStream.FlushFinalBlock();
                    }
                }

                byte[] cipherBytes = cipherStream.ToArray();

                return cipherBytes;
            }
        }

        private byte[] GetKeyFromPassword()
        {
            UnicodeEncoding unicodeEncoding = new UnicodeEncoding();

            byte[] passwordBytes = unicodeEncoding.GetBytes( s_PassPhrase );

            byte[] aesKey = SHA256.Create().ComputeHash( passwordBytes );

            return aesKey;
        }

        private byte[] ReadDataFromFile( string filename )
        {
            string filePath = Path.Combine( Application.persistentDataPath, filename + s_FileExtension );

            if ( !File.Exists( filePath ) )
            {
                return null;
            }

            FileStream fileStream = new FileStream( filePath, FileMode.Open );

            int len = ( int )fileStream.Length;

            byte[] data = new byte[len];

            int bytesRead = fileStream.Read( data, 0, len );

            fileStream.Close();

            return data;
        }

        private void WriteDataToFile( byte[] data, string filename )
        {
            string filePath = Path.Combine( Application.persistentDataPath, filename + s_FileExtension );

            // The slot may lie in a folder of its own (the editor's, see SavegameManager).
            string directory = Path.GetDirectoryName( filePath );
            if ( !string.IsNullOrEmpty( directory ) )
            {
                Directory.CreateDirectory( directory );
            }

            FileStream fileStream = new FileStream( filePath, FileMode.Create );

            fileStream.Write( data, 0, data.Length );

            fileStream.Close();
        }

        #endregion
    }

}
