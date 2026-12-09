BEGIN;

CREATE TABLE "PoliticasPresupuesto" (
    "Id" uuid PRIMARY KEY,
    "ClavePolitica" uuid NOT NULL,
    "OficinaId" uuid NOT NULL REFERENCES "Oficinas"("Id"),
    "AgenteId" uuid REFERENCES "Agentes"("Id"),
    "SolicitudId" uuid REFERENCES "Solicitudes"("Id"),
    "Nombre" text NOT NULL,
    "Limite" numeric(28,12) NOT NULL CHECK ("Limite" >= 0),
    "Moneda" text NOT NULL,
    "Desde" timestamptz NOT NULL,
    "Hasta" timestamptz NOT NULL CHECK ("Hasta" > "Desde"),
    "Revision" bigint NOT NULL CHECK ("Revision" > 0),
    "Activo" boolean NOT NULL,
    "Vigente" boolean NOT NULL,
    "FechaCreacion" timestamptz NOT NULL,
    CHECK ("AgenteId" IS NULL OR "SolicitudId" IS NULL),
    UNIQUE ("OficinaId", "ClavePolitica", "Revision")
);

CREATE UNIQUE INDEX "UX_Presupuesto_Vigente" ON "PoliticasPresupuesto"
    ("OficinaId", "ClavePolitica") WHERE "Vigente";

CREATE TABLE "AdmisionesPresupuesto" (
    "PoliticaId" uuid NOT NULL REFERENCES "PoliticasPresupuesto"("Id"),
    "OperacionId" uuid NOT NULL,
    "LlamadaModeloId" uuid REFERENCES "LlamadasModelo"("Id"),
    "InvocacionHerramientaId" uuid REFERENCES "InvocacionesHerramientas"("Id"),
    "Fecha" timestamptz NOT NULL,
    PRIMARY KEY ("PoliticaId", "OperacionId"),
    CHECK (("LlamadaModeloId" IS NOT NULL AND "InvocacionHerramientaId" IS NULL AND "OperacionId" = "LlamadaModeloId")
        OR ("InvocacionHerramientaId" IS NOT NULL AND "LlamadaModeloId" IS NULL AND "OperacionId" = "InvocacionHerramientaId"))
);

COMMIT;
