namespace Nagaira.Office.Features.InvocacionesHerramientas.Domain;

public sealed class InvocacionHerramienta
{
    public decimal CostoContabilizado => EstadoReserva == "LIQUIDADA"
        ? CostoConfirmado ?? 0 : Math.Max(CostoReservado ?? 0, CostoConfirmado ?? 0);

    public Guid Id { get; private set; }

    public Guid OficinaId { get; private set; }

    public Guid EjecucionId { get; private set; }

    public Guid AccionHerramientaId { get; private set; }

    public Guid? EntornoId { get; private set; }

    public Guid? MensajeOrigenId { get; private set; }

    public long Secuencia { get; private set; }

    public string ClaveIdempotencia { get; private set; } = string.Empty;

    public string HashOperacion { get; private set; } = string.Empty;

    public Guid ParametrosArtefactoId { get; private set; }

    public Guid ConfiguracionEfectivaArtefactoId { get; private set; }

    public string AutorizacionAplicada { get; private set; } = string.Empty;

    public string Estado { get; private set; } = string.Empty;

    public Guid? ResultadoArtefactoId { get; private set; }

    public string? IdentificadorExterno { get; private set; }

    public string? EfectosExternos { get; private set; }

    public string? ErrorCodigo { get; private set; }

    public Guid? TokenArrendamiento { get; private set; }

    public DateTimeOffset? ArrendamientoHasta { get; private set; }

    public long Version { get; private set; }

    public decimal? CostoReservado { get; private set; }

    public decimal? CostoConfirmado { get; private set; }

    public string? Moneda { get; private set; }

    public string EstadoReserva { get; private set; } = string.Empty;

    public DateTimeOffset FechaCreacion { get; private set; }

    public DateTimeOffset? FechaInicio { get; private set; }

    public DateTimeOffset? FechaFin { get; private set; }

    public static InvocacionHerramienta Preparar(Guid oficina, Guid ejecucion, Guid accion, Guid? entorno,
        long secuencia, string clave, string hash, Guid parametros, Guid configuracion, string autorizacion,
        string nivel, DateTimeOffset ahora)
    {
        return new InvocacionHerramienta
        {
            Id = Guid.NewGuid(), OficinaId = oficina, EjecucionId = ejecucion, AccionHerramientaId = accion,
            EntornoId = entorno, Secuencia = secuencia, ClaveIdempotencia = clave, HashOperacion = hash,
            ParametrosArtefactoId = parametros, ConfiguracionEfectivaArtefactoId = configuracion,
            AutorizacionAplicada = autorizacion, Version = 1, FechaCreacion = ahora, EstadoReserva = "NO_APLICA",
            Estado = nivel switch { "PROHIBIDO" => "DENEGADA", "REQUIERE_APROBACION" => "PENDIENTE_APROBACION", _ => "LISTA" }
        };
    }

    public void Decidir(bool aprobar, DateTimeOffset ahora)
    {
        Exigir(Estado == "PENDIENTE_APROBACION");
        Estado = aprobar ? "LISTA" : "DENEGADA";
        if (!aprobar) FechaFin = ahora;
        Version++;
    }

    public Guid Iniciar(DateTimeOffset ahora, int timeout, decimal costo, string moneda)
    {
        Exigir(Estado == "LISTA" && costo >= 0 && timeout > 0);
        Estado = "EN_CURSO";
        ErrorCodigo = null;
        CostoConfirmado = null;
        FechaInicio = ahora;
        ArrendamientoHasta = ahora.AddSeconds(timeout);
        TokenArrendamiento = Guid.NewGuid();
        CostoReservado = costo;
        Moneda = moneda;
        EstadoReserva = "RESERVADA";
        Version++;
        return TokenArrendamiento.Value;
    }

    public void Completar(Guid token, Guid resultado, decimal costo, string? externo, DateTimeOffset ahora)
    {
        Exigir((Estado == "EN_CURSO" || Estado == "INCIERTA" && ErrorCodigo == "ARRENDAMIENTO_VENCIDO") && TokenArrendamiento == token && costo >= 0);
        ResultadoArtefactoId = resultado;
        IdentificadorExterno = externo;
        CostoConfirmado = costo;
        EstadoReserva = costo <= CostoReservado ? "LIQUIDADA" : "INCIERTA";
        Estado = "COMPLETADA";
        FechaFin = ahora;
        TokenArrendamiento = null;
        ArrendamientoHasta = null;
        Version++;
    }

    public void RegistrarResultado(Guid token, Guid artefacto, decimal costo, string? externo,
        ResultadoFuncional resultado, string? codigo, string? motivo, DateTimeOffset ahora)
    {
        Completar(token, artefacto, costo, externo, ahora);
        Estado = resultado switch
        {
            ResultadoFuncional.Exito => "COMPLETADA",
            ResultadoFuncional.Incierto => "INCIERTA",
            _ => "FALLIDA"
        };
        ErrorCodigo = codigo;
        EfectosExternos = System.Text.Json.JsonSerializer.Serialize(new { resultado = resultado.ToString(), motivo });
    }

    public ResultadoFuncional LeerResultado()
    {
        if (EfectosExternos is not null)
        {
            using var documento = System.Text.Json.JsonDocument.Parse(EfectosExternos);
            if (documento.RootElement.TryGetProperty("resultado", out var valor)
                && Enum.TryParse<ResultadoFuncional>(valor.GetString(), out var resultado)) return resultado;
        }
        return Estado switch
        {
            "COMPLETADA" => ResultadoFuncional.Exito,
            "FALLIDA" => ResultadoFuncional.FalloRecuperable,
            "DENEGADA" => ResultadoFuncional.FalloDefinitivo,
            _ => ResultadoFuncional.Incierto
        };
    }

    public string? LeerMotivo()
    {
        if (EfectosExternos is null) return ErrorCodigo;
        using var documento = System.Text.Json.JsonDocument.Parse(EfectosExternos);
        return documento.RootElement.TryGetProperty("motivo", out var motivo) ? motivo.GetString() : ErrorCodigo;
    }

    public void FallarSinIniciar(Guid token, DateTimeOffset ahora)
    {
        Exigir((Estado == "EN_CURSO" || Estado == "INCIERTA" && ErrorCodigo == "ARRENDAMIENTO_VENCIDO") && TokenArrendamiento == token);
        Estado = "FALLIDA";
        EstadoReserva = "LIQUIDADA";
        CostoConfirmado = 0;
        ErrorCodigo = "PROCESO_NO_INICIADO";
        FechaFin = ahora;
        TokenArrendamiento = null;
        ArrendamientoHasta = null;
        Version++;
    }

    public void MarcarIncierta(Guid? token, string codigo, DateTimeOffset ahora, bool conservarToken = false)
    {
        Exigir((Estado == "EN_CURSO" || Estado == "INCIERTA" && ErrorCodigo == "ARRENDAMIENTO_VENCIDO") && TokenArrendamiento == token);
        Estado = "INCIERTA";
        EstadoReserva = "INCIERTA";
        ErrorCodigo = codigo;
        FechaFin = ahora;
        if (!conservarToken) TokenArrendamiento = null;
        ArrendamientoHasta = null;
        Version++;
    }

    public void RestablecerReservaNoEjecutada(Guid token)
    {
        Exigir((Estado == "EN_CURSO" || Estado == "INCIERTA" && ErrorCodigo == "ARRENDAMIENTO_VENCIDO")
            && TokenArrendamiento == token);
        Estado = "LISTA";
        EstadoReserva = "LIQUIDADA";
        CostoConfirmado = 0;
        ErrorCodigo = "RESERVA_NO_CONFIRMADA";
        FechaInicio = null;
        FechaFin = null;
        TokenArrendamiento = null;
        ArrendamientoHasta = null;
        Version++;
    }

    public void ReintentarLectura()
    {
        Exigir(Estado == "INCIERTA" && CostoReservado == 0);
        Estado = "LISTA";
        EstadoReserva = "LIQUIDADA";
        CostoConfirmado = 0;
        ErrorCodigo = null;
        FechaFin = null;
        Version++;
    }

    private static void Exigir(bool condition) => Nagaira.Office.Features.Shared.Domain.ReglasRegistro
        .Requerir(condition, "Transicion de invocacion invalida o turno vencido.");

}
