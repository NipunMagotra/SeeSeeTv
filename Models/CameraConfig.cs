using System;

namespace CPPlusViewer.Models
{
    public class CameraConfig
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Name { get; set; } = "New Camera";
        public string IP { get; set; } = "192.168.1.250";
        public int Port { get; set; } = 554;
        public string Username { get; set; } = "admin";
        public string Password { get; set; } = "";
        public int Channel { get; set; } = 1;
        public int Subtype { get; set; } = 0; // 0 for Main Stream (High quality), 1 for Sub Stream (Low quality)
        public bool IsCustomUrl { get; set; } = false;
        public string CustomUrl { get; set; } = "";

        public CameraConfig Clone()
        {
            return new CameraConfig
            {
                Id = this.Id,
                Name = this.Name,
                IP = this.IP,
                Port = this.Port,
                Username = this.Username,
                Password = this.Password,
                Channel = this.Channel,
                Subtype = this.Subtype,
                IsCustomUrl = this.IsCustomUrl,
                CustomUrl = this.CustomUrl
            };
        }
    }
}
