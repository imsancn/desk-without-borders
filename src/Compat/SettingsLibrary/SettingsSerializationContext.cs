using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Microsoft.PowerToys.Settings.UI.Library
{
    [JsonSourceGenerationOptions(WriteIndented = true, IncludeFields = true)]
    [JsonSerializable(typeof(MouseWithoutBordersSettings))]
    [JsonSerializable(typeof(MouseWithoutBordersProperties))]
    [JsonSerializable(typeof(BoolProperty))]
    [JsonSerializable(typeof(IntProperty))]
    [JsonSerializable(typeof(StringProperty))]
    [JsonSerializable(typeof(HotkeySettings))]
    [JsonSerializable(typeof(GenericProperty<HashSet<string>>))]
    [JsonSerializable(typeof(List<string>))]
    public partial class SettingsSerializationContext : JsonSerializerContext
    {
    }
}
