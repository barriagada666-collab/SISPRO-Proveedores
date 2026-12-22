using Sispro.Core.Dtos;

namespace Sispro.Core.Interfaces;

/// <summary>
/// Puerta de enlace de alto rendimiento para lectura y escritura transaccional directa
/// sobre bases Microsoft Access (.mdb / .accdb) de Proveedores y sus relaciones OT_PROV.
/// </summary>
public interface IAccessProviderGateway : IDisposable
{
    AccessProviderQueryResult QueryProviders(string mdbPath, string? filter = null);
    AccessHealthReport InspectHealth(string mdbPath);
    IReadOnlyList<AccessWorkOrderSummary> GetProviderWorkOrders(string mdbPath, int idProv, int maxRows = 250);
    AccessProviderRecord CreateProvider(string mdbPath, AccessProviderSaveRequest request);
    AccessProviderRecord UpdateProvider(string mdbPath, AccessProviderSaveRequest request);
    void DeleteProvider(string mdbPath, int idProv, string originalNombre);
    int ReassignWorkOrders(string mdbPath, int sourceIdProv, int targetIdProv);
    AccessSanitizeResult SanitizeDatabase(string mdbPath, AccessSanitizeOptions options);
}
