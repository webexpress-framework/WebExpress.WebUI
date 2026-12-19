using System;
using System.Text.Json.Serialization;

namespace WebExpress.WebUI.WebNotification.Model
{
    /// <summary>
    /// Represents a notification with various properties such as id, heading, message, durability, icon, creation time, progress, and type.
    /// </summary>
    public class Notification : INotification
    {
        /// <summary>
        /// Gets or sets the notification id.
        /// </summary>
        [JsonPropertyName("id")]
        public Guid Id { get; internal set; } = Guid.NewGuid();

        /// <summary>
        /// Gets or sets the heading.
        /// </summary>
        [JsonPropertyName("heading")]
        public string Heading { get; set; }

        /// <summary>
        /// Gets or sets the notification message.
        /// </summary>
        [JsonPropertyName("message")]
        public string Message { get; set; }

        /// <summary>
        /// Gets or sets the lifetime of the notification.
        /// </summary>
        [JsonPropertyName("durability")]
        public int Durability { get; set; }

        /// <summary>
        /// Returns the icon. Can be null.
        /// </summary>
        [JsonPropertyName("icon")]
        public string Icon { get; set; }

        /// <summary>
        /// Gets or sets the icon drawn in front of the heading: a symbolic name of the icon set
        /// or a css class string. Can be null.
        /// </summary>
        [JsonPropertyName("headingIcon")]
        public string HeadingIcon { get; set; }

        /// <summary>
        /// Gets or sets the address the notification is about. Can be null.
        /// </summary>
        public string Link { get; set; }

        /// <summary>
        /// Returns the creation time in utc.
        /// </summary>
        [JsonPropertyName("created")]
        public DateTime Created { get; internal set; } = DateTime.UtcNow;

        /// <summary>
        /// Progress as a percentage: 0–100%. Values less than 0 indicate no progress.
        /// </summary>
        [JsonPropertyName("progress")]
        public int Progress { get; set; } = -1;

        /// <summary>
        /// Gets or sets the notification type.
        /// </summary>
        [JsonPropertyName("type"), JsonConverter(typeof(TypeNotificationConverter))]
        public TypeNotification Type { get; set; }

        /// <summary>
        /// Constructor
        /// </summary>
        public Notification()
        {
        }
    }
}
