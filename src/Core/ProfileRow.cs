namespace Walpicon;

internal sealed record ProfileRow(SavedProfile Profile, bool Current, bool Applied)
{
    public string Title => Layout.Caption(Profile.Data.Displays);
    public string Details => Layout.Details(Profile.Data.Displays);
    public string Badge => Applied ? "Применён" : Current ? "Для этих экранов" : "";
    public string Subtitle => Layout.Count(Profile.Data.Icons.Length, "значок", "значка", "значков") +
        "   ·   " + Profile.Data.SavedAt.ToLocalTime().ToString("dd.MM.yyyy   HH:mm");
}
