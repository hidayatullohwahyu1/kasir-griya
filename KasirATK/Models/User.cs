namespace KasirATK.Models;

public class User
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Role { get; set; } = "KASIR";   // PEMILIK atau KASIR
    public string PinHash { get; set; } = "";
    public bool IsActive { get; set; } = true;

    public bool IsOwner => Role == "PEMILIK";
}
