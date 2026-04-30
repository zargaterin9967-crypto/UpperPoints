using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace WpfApp2
{
    public class DatabaseManager
    {
        private string filePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "users.json");
        private List<User> users;

        public DatabaseManager()
        {
            users = LoadUsers();
        }

        private List<User> LoadUsers()
        {
            try
            {
                if (File.Exists(filePath))
                {
                    string json = File.ReadAllText(filePath);
                    var options = new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    };
                    return JsonSerializer.Deserialize<List<User>>(json, options) ?? new List<User>();
                }
            }
            catch { }
            return new List<User>();
        }

        private void SaveUsers()
        {
            try
            {
                string json = JsonSerializer.Serialize(users, new JsonSerializerOptions
                {
                    WriteIndented = true
                });
                File.WriteAllText(filePath, json);
            }
            catch { }
        }

        public bool UserExists(string username, string email)
        {
            return users.Any(u => u.Username == username || u.Email == email);
        }

        public bool AddUser(User newUser)
        {
            if (UserExists(newUser.Username, newUser.Email))
                return false;

            users.Add(newUser);
            SaveUsers();
            return true;
        }

        public bool ValidateLogin(string username, string password)
        {
            var user = users.FirstOrDefault(u => u.Username == username);
            return user != null && user.Password == password;
        }

        public User GetUser(string username)
        {
            return users.FirstOrDefault(u => u.Username == username);
        }

        public void UpdateUser(User user)
        {
            var existingUser = users.FirstOrDefault(u => u.Username == user.Username);
            if (existingUser != null)
            {
                users.Remove(existingUser);
                users.Add(user);
                SaveUsers();
            }
        }
    }
}