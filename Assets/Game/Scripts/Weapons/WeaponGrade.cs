/// <summary>
/// Weapon quality grade. Matches Content/Weapons folder suffix +1…+4.
/// 粗制=1, 普通=2, 精良=3, 上古=4.
/// </summary>
public enum WeaponGrade
{
    Crude = 1,
    Common = 2,
    Fine = 3,
    Ancient = 4,
}

public static class WeaponGradeUtil
{
    public static string ToDisplayName(WeaponGrade grade)
    {
        switch (grade)
        {
            case WeaponGrade.Crude: return "粗制";
            case WeaponGrade.Common: return "普通";
            case WeaponGrade.Fine: return "精良";
            case WeaponGrade.Ancient: return "上古";
            default: return grade.ToString();
        }
    }

    public static bool TryParseSuffix(string folderName, out WeaponGrade grade, out string baseName)
    {
        grade = WeaponGrade.Common;
        baseName = folderName ?? string.Empty;
        if (string.IsNullOrEmpty(folderName))
            return false;

        var plus = folderName.LastIndexOf('+');
        if (plus < 0 || plus >= folderName.Length - 1)
            return false;

        var suffix = folderName.Substring(plus + 1);
        if (!int.TryParse(suffix, out var n) || n < 1 || n > 4)
            return false;

        grade = (WeaponGrade)n;
        baseName = folderName.Substring(0, plus);
        return true;
    }
}
