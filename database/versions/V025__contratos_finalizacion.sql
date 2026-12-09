BEGIN;

CREATE TABLE "ContratosFinalizacion" (
    "Id" uuid PRIMARY KEY,
    "OficinaId" uuid NOT NULL REFERENCES "Oficinas"("Id"),
    "SolicitudId" uuid NOT NULL REFERENCES "Solicitudes"("Id"),
    "TareaId" uuid REFERENCES "Tareas"("Id"),
    "PoliticaOrquestacionId" uuid NOT NULL REFERENCES "PoliticasOrquestacion"("Id"),
    "ContratoAnteriorId" uuid REFERENCES "ContratosFinalizacion"("Id"),
    "Revision" integer NOT NULL CHECK ("Revision" > 0),
    "Objetivo" text NOT NULL,
    "Criterios" text NOT NULL,
    "Fuentes" jsonb NOT NULL,
    "Huella" varchar(64) NOT NULL,
    "ModoRevision" text NOT NULL CHECK ("ModoRevision" IN ('USUARIO', 'AGENTE')),
    "ExigirRevisorDistinto" boolean NOT NULL,
    "FechaCreacion" timestamptz NOT NULL
);

CREATE UNIQUE INDEX "UX_Contrato_TareaRevision" ON "ContratosFinalizacion"
    ("SolicitudId", "TareaId", "Revision") WHERE "TareaId" IS NOT NULL;
CREATE UNIQUE INDEX "UX_Contrato_SolicitudRevision" ON "ContratosFinalizacion"
    ("SolicitudId", "Revision") WHERE "TareaId" IS NULL;

ALTER TABLE "Artefactos"
    ADD COLUMN "ContratoFinalizacionId" uuid REFERENCES "ContratosFinalizacion"("Id"),
    ADD COLUMN "ArtefactoAnteriorId" uuid REFERENCES "Artefactos"("Id"),
    ADD COLUMN "RevisionEntregable" integer,
    ADD COLUMN "Evidencias" text;

ALTER TABLE "Aprobaciones"
    ADD COLUMN "ContratoFinalizacionId" uuid REFERENCES "ContratosFinalizacion"("Id");

COMMIT;
