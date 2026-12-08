namespace Nagaira.Office.Features.Shared.Domain;

public interface IConfiguracionOficina
{
    Guid Id { get; }
    Guid OficinaId { get; }
    long Revision { get; }
    bool Activo { get; }
}

public interface IConfiguracionOficina<TSelf, in TDatos> : IConfiguracionOficina
    where TSelf : IConfiguracionOficina<TSelf, TDatos>
{
    static abstract TSelf Crear(Guid oficina, Guid id, TDatos datos, DateTimeOffset fecha);
    void Actualizar(TDatos datos, long revision, bool activo, DateTimeOffset fecha);
}
