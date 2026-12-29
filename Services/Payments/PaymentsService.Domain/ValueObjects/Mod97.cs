namespace PaymentsService.Domain.ValueObjects;

// ISO 7064 MOD 97-10: kontrolni broj za poziv na broj (model 97) i za racun u Srbiji
// (poslednje dve cifre racuna od 18 cifara).
public static class Mod97
{
    // Dve kontrolne cifre za niz cifara: 98 - (broj * 100 mod 97).
    public static string ControlDigits(string digits)
    {
        if (digits.Length == 0 || !digits.All(char.IsAsciiDigit))
            throw new ArgumentException("Only digits are allowed.", nameof(digits));

        var remainder = 0;
        foreach (var c in digits + "00")
            remainder = (remainder * 10 + (c - '0')) % 97;
        return (98 - remainder).ToString("D2");
    }

    // Racun "160-0000000012345-67" ili "160000000001234567" -> 18 cifara, ili null ako nije ispravan.
    public static string? NormalizeAccount(string? account)
    {
        if (string.IsNullOrWhiteSpace(account))
            return null;

        var parts = account.Trim().Split('-');
        var digits = parts.Length == 3 ? parts[0] + parts[1].PadLeft(13, '0') + parts[2] : account.Trim();
        if (digits.Length != 18 || !digits.All(char.IsAsciiDigit))
            return null;

        return ControlDigits(digits[..16]) == digits[16..] ? digits : null;
    }

    // 18 cifara -> "160-0000000012345-67" (oblik sa uplatnice).
    public static string FormatAccount(string digits) => $"{digits[..3]}-{digits[3..16]}-{digits[16..]}";
}
