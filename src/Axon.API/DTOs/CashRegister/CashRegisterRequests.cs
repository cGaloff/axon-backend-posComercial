namespace Axon.API.DTOs.CashRegister;

public record CreateCashRegisterRequest(string Name, string Description = "");

public record UpdateCashRegisterRequest(string Name, string Description = "");

public record ToggleCashRegisterRequest(bool Active);
