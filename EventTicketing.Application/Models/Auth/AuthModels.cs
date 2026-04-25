namespace EventTicketing.Application.Models.Auth;

public record RegisterModel(string Email, string Password, string FullName);
public record LoginModel(string Email, string Password);