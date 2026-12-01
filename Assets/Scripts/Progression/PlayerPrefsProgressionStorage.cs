using System;
using System.IO;
using UnityEngine;

namespace Progression
{
    public interface IProgressionStorage
    {
        // A missing slot returns null. A failed read or write throws an IOException.
        string Read(int slot);
        void Write(int slot, string json);
    }

    public sealed class PlayerPrefsProgressionStorage : IProgressionStorage
    {
        private readonly string keyPrefix;
        private bool cacheIsUncertain;

        public PlayerPrefsProgressionStorage(string keyPrefix)
        {
            if (string.IsNullOrWhiteSpace(keyPrefix))
                throw new ArgumentException("A save key prefix is required.", nameof(keyPrefix));

            this.keyPrefix = keyPrefix;
        }

        public string Read(int slot)
        {
            if (cacheIsUncertain)
                throw new IOException("The progression save cache could not be restored.");

            string key = SlotKey(slot);
            return PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;
        }

        public void Write(int slot, string json)
        {
            string key = SlotKey(slot);
            string previous = Read(slot);
            bool staged = false;

            try
            {
                PlayerPrefs.SetString(key, json);
                staged = true;
                PlayerPrefs.Save();
            }
            catch (PlayerPrefsException error)
            {
                if (staged)
                {
                    // Discard the failed write from the live PlayerPrefs cache.
                    try
                    {
                        if (previous == null)
                            PlayerPrefs.DeleteKey(key);
                        else
                            PlayerPrefs.SetString(key, previous);
                    }
                    catch (PlayerPrefsException)
                    {
                        cacheIsUncertain = true;
                    }
                }

                throw new IOException("Could not save progression to PlayerPrefs.", error);
            }
        }

        private string SlotKey(int slot)
        {
            return slot == 0 ? keyPrefix + ".0" : keyPrefix + ".1";
        }
    }
}
