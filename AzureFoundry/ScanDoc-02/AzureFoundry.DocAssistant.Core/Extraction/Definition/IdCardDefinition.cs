using System.Globalization;

namespace AzureFoundry.DocAssistant.Core.Extraction.Definitions;


public sealed class IdCardDefinition : DocumentDefinitionBase
{
    public override DocumentClassification docClassification => DocumentClassification.IdCard;

    public override string Name => "ID card";

    public override string Description =>
        "Indonesian national ID card (KTP): PROVINSI and KOTA/KABUPATEN printed at the top, " +
        "a 16-digit NIK, name, place and date of birth, address, religion, marital status, occupation, nationality.";

    public override bool Sensitive => true;

    public override IReadOnlyList<FieldSpec> Fields { get; } =
    [
        new("nik", "NIK", FieldType.Text, Required: true, Hint: "16 digits, no spaces", Sensitive: true),
        new("name", "Name", FieldType.Text, Required: true),
        new("place_of_birth", "Place of birth", FieldType.Text),
        new("date_of_birth", "Date of birth", FieldType.Date, Required: true, Sensitive: true),
        new("gender", "Gender", FieldType.Text, Hint: "LAKI-LAKI or PEREMPUAN"),
        new("address", "Address", FieldType.Text, Sensitive: true),
        new("rt_rw", "RT/RW", FieldType.Text, Sensitive: true),
        new("village", "Village (Kelurahan/Desa)", FieldType.Text),
        new("district", "District (Kecamatan)", FieldType.Text),
        new("religion", "Religion", FieldType.Text),
        new("marital_status", "Marital status", FieldType.Text),
        new("occupation", "Occupation", FieldType.Text),
        new("nationality", "Nationality", FieldType.Text),
        new("valid_until", "Valid until", FieldType.Text, Hint: "Write it as shown, e.g. SEUMUR HIDUP"),
    ];

    public override DocumentSummary Summarize(DocumentData data)
    {
        var name = data.Value("name");
        return new DocumentSummary(name is null ? "ID card" : $"ID card - {name}", null, null, name);
    }

    protected override IEnumerable<ValidationFinding> ValidateSpecific(DocumentData data)
    {
        var nik = new string([.. (data.Value("nik") ?? "").Where(char.IsDigit)]);
        if (data.Value("nik") is null)
        {
            yield break; 
        }

        if (nik.Length != 16 || data.Value("nik")!.Any(c => !char.IsDigit(c) && !char.IsWhiteSpace(c)))
        {
            yield return new ValidationFinding("nik", "The NIK must be 16 digits.");
            yield break;
        }

        var day = int.Parse(nik.AsSpan(6, 2), CultureInfo.InvariantCulture);
        var month = int.Parse(nik.AsSpan(8, 2), CultureInfo.InvariantCulture);
        var twoDigitYear = int.Parse(nik.AsSpan(10, 2), CultureInfo.InvariantCulture);
        var isFemaleByNik = day > 40;
        var birthDay = isFemaleByNik ? day - 40 : day;

        if (birthDay is < 1 or > 31 || month is < 1 or > 12)
        {
            yield return new ValidationFinding("nik", "The six birth-date digits inside the NIK are not valid. Check the NIK digits again.");
            yield break;
        }

        var birthDate = ToDate(data.Value("date_of_birth"));
        if (birthDate is not null &&
            (birthDate.Value.Day != birthDay || birthDate.Value.Month != month || birthDate.Value.Year % 100 != twoDigitYear))
        {
            yield return new ValidationFinding("nik", "The date of birth encoded in the NIK does not match the date of birth read from the document.");
        }

        var gender = data.Value("gender")?.Trim().ToUpperInvariant();
        if (gender is not null)
        {
            var isFemale = gender.StartsWith("PEREMPUAN", StringComparison.Ordinal) || gender == "P";
            var isMale = gender.StartsWith("LAKI", StringComparison.Ordinal) || gender == "L";
            if ((isFemale && !isFemaleByNik) || (isMale && isFemaleByNik))
            {
                yield return new ValidationFinding("gender", "The gender does not match the NIK.");
            }
        }
    }
}
