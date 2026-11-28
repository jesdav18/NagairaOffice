namespace Nagaira.Office.Features.Shared.Domain;

public interface IRegistro<TKey, in TDatos>
{
    TKey Clave { get; }

    bool Disponible { get; }

    bool BajaLogica { get; }

    void Actualizar(TDatos datos, DateTimeOffset fecha);

    void DarDeBaja(DateTimeOffset fecha);
}
