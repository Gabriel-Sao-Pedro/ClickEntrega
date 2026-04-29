namespace ClickEntrega.Models.DTOs
{
    public class AuthResponseDto<TUser>
    {
        public string Token { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public TUser User { get; set; } = default!;
    }
}
