namespace Axon.API.DTOs.Inventory;

public record CreateUnitRequest(string Name, string Abbreviation);

public record UpdateUnitRequest(string Name, string Abbreviation);
