using System;

namespace WpfApp2
{
    public class User
    {
        public string Username { get; set; }
        public string Email { get; set; }
        public string Password { get; set; }
        public DateTime RegistrationDate { get; set; }
        public string Token { get; set; }
        public int Balance { get; set; }
    }
}