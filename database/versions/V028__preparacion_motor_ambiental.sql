BEGIN;

ALTER TABLE "ConfiguracionAmbienteOficina"
    ADD COLUMN "VersionConfiguracion" bigint NOT NULL DEFAULT 1 CHECK ("VersionConfiguracion" > 0),
    ADD COLUMN "ConfiguracionRuntime" jsonb CHECK ("ConfiguracionRuntime" IS NULL OR jsonb_typeof("ConfiguracionRuntime") = 'object');

ALTER TABLE "ValoresInicialesAmbiente"
    ADD COLUMN "VersionConfiguracion" bigint NOT NULL DEFAULT 1 CHECK ("VersionConfiguracion" > 0),
    ADD COLUMN "ConfiguracionRuntimeOficina" jsonb CHECK ("ConfiguracionRuntimeOficina" IS NULL OR jsonb_typeof("ConfiguracionRuntimeOficina") = 'object'),
    ADD COLUMN "ConfiguracionAnfitrion" jsonb CHECK ("ConfiguracionAnfitrion" IS NULL OR jsonb_typeof("ConfiguracionAnfitrion") = 'object');

CREATE OR REPLACE FUNCTION configurar_ambiente_oficina() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    INSERT INTO "ConfiguracionAmbienteOficina"
        ("OficinaId", "PerfilPredeterminadoId", "MaximoPersonajes", "ReservaSegundos", "DesconexionSegundos", "ConfiguracionRuntime")
    SELECT NEW."Id", d."PerfilId", d."MaximoPersonajes", d."ReservaSegundos", d."DesconexionSegundos", d."ConfiguracionRuntimeOficina"
    FROM "ValoresInicialesAmbiente" d;
    RETURN NEW;
END $$;

ALTER TABLE "SesionesAmbientales"
    ADD COLUMN "AparienciaId" uuid,
    ADD COLUMN "VersionCheckpoint" bigint,
    ADD COLUMN "VersionFormatoCheckpoint" integer,
    ADD COLUMN "SecuenciaCheckpoint" bigint,
    ADD COLUMN "GeneracionReproduccion" uuid,
    ADD COLUMN "InstanteSimulacion" timestamptz,
    ADD COLUMN "FechaCheckpoint" timestamptz,
    ADD COLUMN "VersionConfiguracionAplicada" bigint,
    ADD COLUMN "FechaUltimaObservacion" timestamptz,
    ADD COLUMN "FechaCierre" timestamptz,
    ADD COLUMN "MotivoCierre" text;

ALTER TABLE "SesionesAmbientales"
    ADD CONSTRAINT "UQ_SesionesAmbientales_Oficina_Id" UNIQUE ("OficinaId", "Id"),
    ADD CONSTRAINT "FK_SesionesAmbientales_AparienciaOficina" FOREIGN KEY ("AparienciaId", "OficinaId") REFERENCES "OficinasApariencias" ("Id", "OficinaId") ON DELETE RESTRICT,
    ADD CONSTRAINT "FK_SesionesAmbientales_RevisionApariencia" FOREIGN KEY ("RevisionId", "AparienciaId") REFERENCES "RevisionesApariencia" ("Id", "AparienciaId") ON DELETE RESTRICT,
    ADD CONSTRAINT "CK_SesionesAmbientales_Checkpoint" CHECK (
        num_nonnulls("VersionCheckpoint", "VersionFormatoCheckpoint", "SecuenciaCheckpoint", "GeneracionReproduccion", "InstanteSimulacion", "FechaCheckpoint", "VersionConfiguracionAplicada") = 0
        OR (
            num_nonnulls("VersionCheckpoint", "VersionFormatoCheckpoint", "SecuenciaCheckpoint", "GeneracionReproduccion", "InstanteSimulacion", "FechaCheckpoint", "VersionConfiguracionAplicada") = 7
            AND "AparienciaId" IS NOT NULL
            AND "VersionCheckpoint" > 0 AND "VersionFormatoCheckpoint" > 0
            AND "SecuenciaCheckpoint" >= 0 AND "VersionConfiguracionAplicada" > 0
        )
    ),
    ADD CONSTRAINT "CK_SesionesAmbientales_Estado" CHECK ("Estado" IN ('ACTIVA', 'DETENIDA')),
    ADD CONSTRAINT "CK_SesionesAmbientales_Cierre" CHECK (
        ("FechaCierre" IS NULL AND "MotivoCierre" IS NULL AND ("Estado" = 'ACTIVA' OR "VersionCheckpoint" IS NULL))
        OR ("Estado" = 'DETENIDA' AND "FechaCierre" IS NOT NULL AND "MotivoCierre" IS NOT NULL AND length(btrim("MotivoCierre")) > 0)
    );

UPDATE "SesionesAmbientales" s
SET "AparienciaId" = r."AparienciaId"
FROM "RevisionesApariencia" r
WHERE r."Id" = s."RevisionId";

CREATE INDEX "IX_SesionesAmbientales_Checkpoint" ON "SesionesAmbientales" ("OficinaId", "FechaCheckpoint" DESC, "Id");
CREATE INDEX "IX_SesionesAmbientales_Apariencia" ON "SesionesAmbientales" ("AparienciaId", "OficinaId");
CREATE INDEX "IX_SesionesAmbientales_Revision" ON "SesionesAmbientales" ("RevisionId", "AparienciaId");

CREATE TABLE "ComandosAmbientales" (
    "Id" uuid NOT NULL PRIMARY KEY,
    "OficinaId" uuid NOT NULL REFERENCES "Oficinas" ("Id") ON DELETE RESTRICT,
    "ClaveIdempotencia" uuid NOT NULL,
    "Orden" bigint GENERATED ALWAYS AS IDENTITY NOT NULL,
    "UsuarioId" uuid NOT NULL REFERENCES "Usuarios" ("Id") ON DELETE RESTRICT,
    "Operacion" text NOT NULL,
    "RevisionEsperadaId" uuid NOT NULL REFERENCES "RevisionesApariencia" ("Id") ON DELETE RESTRICT,
    "VersionConfiguracionEsperada" bigint NOT NULL CHECK ("VersionConfiguracionEsperada" > 0),
    "SesionEsperadaId" uuid,
    "GeneracionEsperada" uuid,
    "Parametros" jsonb,
    "HashSolicitud" text NOT NULL CHECK ("HashSolicitud" ~ '^[a-fA-F0-9]{64}$'),
    "Estado" text NOT NULL,
    "SesionResultadoId" uuid,
    "VersionCheckpointResultado" bigint,
    "Resultado" jsonb,
    "ErrorCodigo" text,
    "ErrorDetalle" text,
    "FechaRecepcion" timestamptz NOT NULL,
    "FechaResolucion" timestamptz,
    "FechaDepuracionProgramada" timestamptz,
    "FechaDepuracion" timestamptz,
    CONSTRAINT "UQ_ComandosAmbientales_Idempotencia" UNIQUE ("OficinaId", "ClaveIdempotencia"),
    CONSTRAINT "UQ_ComandosAmbientales_Orden" UNIQUE ("OficinaId", "Orden"),
    CONSTRAINT "FK_ComandosAmbientales_SesionEsperada" FOREIGN KEY ("OficinaId", "SesionEsperadaId") REFERENCES "SesionesAmbientales" ("OficinaId", "Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_ComandosAmbientales_SesionResultado" FOREIGN KEY ("OficinaId", "SesionResultadoId") REFERENCES "SesionesAmbientales" ("OficinaId", "Id") ON DELETE RESTRICT,
    CONSTRAINT "CK_ComandosAmbientales_Operacion" CHECK ("Operacion" IN ('INICIAR', 'ORDENAR', 'CANCELAR_ACTIVIDAD', 'DETENER')),
    CONSTRAINT "CK_ComandosAmbientales_Estado" CHECK ("Estado" IN ('PENDIENTE', 'CONFIRMADO', 'RECHAZADO')),
    CONSTRAINT "CK_ComandosAmbientales_Contexto" CHECK (
        ("SesionEsperadaId" IS NULL AND "GeneracionEsperada" IS NULL AND "Operacion" = 'INICIAR')
        OR ("SesionEsperadaId" IS NOT NULL AND "GeneracionEsperada" IS NOT NULL)
    ),
    CONSTRAINT "CK_ComandosAmbientales_Json" CHECK (
        ("Parametros" IS NULL OR jsonb_typeof("Parametros") = 'object')
        AND ("Resultado" IS NULL OR jsonb_typeof("Resultado") = 'object')
    ),
    CONSTRAINT "CK_ComandosAmbientales_Resolucion" CHECK (
        ("Estado" = 'PENDIENTE' AND "Parametros" IS NOT NULL AND "FechaResolucion" IS NULL
            AND "SesionResultadoId" IS NULL AND "VersionCheckpointResultado" IS NULL
            AND "Resultado" IS NULL AND "ErrorCodigo" IS NULL AND "ErrorDetalle" IS NULL
            AND "FechaDepuracionProgramada" IS NULL AND "FechaDepuracion" IS NULL)
        OR ("Estado" = 'CONFIRMADO' AND "FechaResolucion" IS NOT NULL AND "SesionResultadoId" IS NOT NULL
            AND "VersionCheckpointResultado" IS NOT NULL AND "VersionCheckpointResultado" > 0
            AND "ErrorCodigo" IS NULL AND "ErrorDetalle" IS NULL
            AND ("Resultado" IS NOT NULL OR "FechaDepuracion" IS NOT NULL))
        OR ("Estado" = 'RECHAZADO' AND "FechaResolucion" IS NOT NULL
            AND "ErrorCodigo" IS NOT NULL AND length(btrim("ErrorCodigo")) > 0
            AND "SesionResultadoId" IS NULL AND "VersionCheckpointResultado" IS NULL AND "Resultado" IS NULL)
    ),
    CONSTRAINT "CK_ComandosAmbientales_Retencion" CHECK (
        ("FechaDepuracion" IS NULL AND "Parametros" IS NOT NULL)
        OR ("FechaDepuracion" IS NOT NULL AND "Estado" <> 'PENDIENTE'
            AND "Parametros" IS NULL AND "Resultado" IS NULL AND "ErrorDetalle" IS NULL)
    ),
    CONSTRAINT "CK_ComandosAmbientales_Fechas" CHECK (
        ("FechaResolucion" IS NULL OR "FechaResolucion" >= "FechaRecepcion")
        AND ("Estado" = 'PENDIENTE' OR ("FechaDepuracionProgramada" IS NOT NULL AND "FechaDepuracionProgramada" >= "FechaResolucion"))
        AND ("FechaDepuracion" IS NULL OR ("FechaDepuracionProgramada" IS NOT NULL AND "FechaDepuracion" >= "FechaDepuracionProgramada"))
    )
);

CREATE INDEX "IX_ComandosAmbientales_Pendientes" ON "ComandosAmbientales" ("OficinaId", "Orden") WHERE "Estado" = 'PENDIENTE';
CREATE INDEX "IX_ComandosAmbientales_Historial" ON "ComandosAmbientales" ("OficinaId", "FechaRecepcion" DESC, "Id");
CREATE INDEX "IX_ComandosAmbientales_Depuracion" ON "ComandosAmbientales" ("FechaDepuracionProgramada", "Id") WHERE "Estado" <> 'PENDIENTE' AND "FechaDepuracion" IS NULL;
CREATE INDEX "IX_ComandosAmbientales_Usuario" ON "ComandosAmbientales" ("UsuarioId");
CREATE INDEX "IX_ComandosAmbientales_Revision" ON "ComandosAmbientales" ("RevisionEsperadaId");
CREATE INDEX "IX_ComandosAmbientales_SesionEsperada" ON "ComandosAmbientales" ("OficinaId", "SesionEsperadaId");
CREATE INDEX "IX_ComandosAmbientales_SesionResultado" ON "ComandosAmbientales" ("OficinaId", "SesionResultadoId");

COMMIT;
