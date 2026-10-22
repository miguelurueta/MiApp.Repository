using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.Expedientes;

// Pure query construction/cardinality rule shared by detail and edit reads.
internal static class ExpedienteOrganizationReadSupport
{
    internal static QueryOptions Query(int areaId, string alias) => new()
    {
        TableName = "areas_depart_radicacion",
        DefaultAlias = alias,
        RawSelect = "DISTINCT Registro_Organigrama_Id_Organigrama AS IdOrganigrama",
        Filters = new() { ["Codigo_Area"] = areaId },
        RawConditions = ["AND Registro_Organigrama_Id_Organigrama > 0"],
        Limit = 2
    };

    internal static int? Resolve(IEnumerable<ExpedienteOrganizationReadRow> rows)
    {
        var ids = rows.Select(row => row.IdOrganigrama)
            .Where(id => id is > 0).Distinct().Take(2).ToArray();
        return ids.Length == 1 ? ids[0] : null;
    }
}

internal sealed class ExpedienteOrganizationReadRow
{
    public int? IdOrganigrama { get; init; }
}
