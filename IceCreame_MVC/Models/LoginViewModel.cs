using Newtonsoft.Json;

namespace IceCreame_MVC.Models
{
    // This model represents the entire JSON object from the API
    public class LoginResponseModel
    {
        [JsonProperty("token")]
        public string? Token { get; set; }

        [JsonProperty("user")]
        public UserResponseModel? User { get; set; }
    }

    // This represents the nested "user" object
    public class UserResponseModel
    {
        [JsonProperty("UserId")]
        public int UserId { get; set; } // We expect an int directly

        [JsonProperty("UserName")]
        public string? UserName { get; set; }

        [JsonProperty("Role")]
        public string? Role { get; set; }

        // Add any other user properties you need, like Email
    }
}