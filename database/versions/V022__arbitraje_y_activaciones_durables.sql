BEGIN;

ALTER TABLE "Tareas" ADD COLUMN "Version" bigint NOT NULL DEFAULT 0;
ALTER TABLE "Conversaciones" ADD COLUMN "Version" bigint NOT NULL DEFAULT 0;

CREATE TABLE "ActivacionesAgentes" (
    "Id" uuid PRIMARY KEY,
    "OficinaId" uuid NOT NULL REFERENCES "Oficinas"("Id"),
    "ConversacionId" uuid NOT NULL REFERENCES "Conversaciones"("Id"),
    "AgenteId" uuid NOT NULL REFERENCES "Agentes"("Id"),
    "SolicitudId" uuid REFERENCES "Solicitudes"("Id"),
    "TareaId" uuid REFERENCES "Tareas"("Id"),
    "EjecucionId" uuid NOT NULL REFERENCES "Ejecuciones"("Id"),
    "ClaveOperacion" text NOT NULL,
    "Tipo" text NOT NULL,
    "FechaCreacion" timestamptz NOT NULL,
    CONSTRAINT "UX_Activacion_ConversacionClave" UNIQUE ("ConversacionId", "ClaveOperacion")
);

CREATE INDEX "IX_Activacion_Ejecucion" ON "ActivacionesAgentes" ("EjecucionId");

INSERT INTO "ActivacionesAgentes" (
    "Id", "OficinaId", "ConversacionId", "AgenteId", "SolicitudId", "TareaId",
    "EjecucionId", "ClaveOperacion", "Tipo", "FechaCreacion"
)
SELECT "Id", "OficinaId", "ConversacionId", "AgenteId", "SolicitudId", "TareaId",
    "Id", "ClaveOperacion", "Tipo", "FechaHoraInicio"
FROM "Ejecuciones"
WHERE "ConversacionId" IS NOT NULL AND "ClaveOperacion" IS NOT NULL AND "Tipo" IS NOT NULL;

CREATE TABLE "DecisionesEstado" (
    "Id" uuid PRIMARY KEY,
    "OficinaId" uuid NOT NULL REFERENCES "Oficinas"("Id"),
    "ConversacionId" uuid NOT NULL REFERENCES "Conversaciones"("Id"),
    "EjecucionId" uuid NOT NULL REFERENCES "Ejecuciones"("Id"),
    "MensajeRespuestaId" uuid NOT NULL REFERENCES "Mensajes"("Id"),
    "SolicitudId" uuid REFERENCES "Solicitudes"("Id"),
    "TareaId" uuid REFERENCES "Tareas"("Id"),
    "VersionSolicitud" bigint,
    "VersionTarea" bigint,
    "Propuesta" jsonb NOT NULL,
    "Decision" jsonb NOT NULL,
    "Estado" text NOT NULL CHECK ("Estado" IN ('PENDIENTE', 'CONFIRMADA', 'DESCARTADA')),
    "Motivo" text,
    "FechaCreacion" timestamptz NOT NULL,
    "FechaConfirmacion" timestamptz,
    CONSTRAINT "UX_Decision_Respuesta" UNIQUE ("MensajeRespuestaId"),
    CHECK (("Estado" = 'PENDIENTE') = ("FechaConfirmacion" IS NULL))
);

CREATE INDEX "IX_Decision_EjecucionEstado" ON "DecisionesEstado" ("EjecucionId", "Estado");

CREATE TABLE "EfectosDecision" (
    "Id" uuid PRIMARY KEY,
    "DecisionEstadoId" uuid NOT NULL REFERENCES "DecisionesEstado"("Id"),
    "ClaveOperacion" text NOT NULL,
    "Estado" text NOT NULL CHECK ("Estado" IN ('PENDIENTE', 'CONFIRMADO', 'DESCARTADO')),
    "FechaCreacion" timestamptz NOT NULL,
    "FechaConfirmacion" timestamptz,
    CONSTRAINT "UX_Efecto_DecisionClave" UNIQUE ("DecisionEstadoId", "ClaveOperacion"),
    CHECK (("Estado" = 'PENDIENTE') = ("FechaConfirmacion" IS NULL))
);

COMMIT;
