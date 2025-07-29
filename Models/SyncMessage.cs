using System.Text.Json;

namespace AdherentSyncApp.Models
{
    public class SyncMessage
    {
        public string Action { get; set; }
        public JsonElement Payload { get; set; }
    }
}
