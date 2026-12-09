BEGIN;

CREATE TABLE "SesionesAgentes" (
    "Id" uuid PRIMARY KEY,
    "OficinaId" uuid NOT NULL REFERENCES "Oficinas"("Id"),
    "ConversacionId" uuid NOT NULL REFERENCES "Conversaciones"("Id"),
    "AgenteId" uuid NOT NULL REFERENCES "Agentes"("Id"),
    "TareaId" uuid REFERENCES "Tareas"("Id"),
    "ModeloId" uuid REFERENCES "Modelos"("Id"),
    "ProveedorId" uuid REFERENCES "Proveedores"("Id"),
    "Alcance" text NOT NULL,
    "HuellaConfiguracion" varchar(64) NOT NULL,
    "Estado" text NOT NULL CHECK ("Estado" IN ('ACTIVA', 'CERRADA')),
    "MotivoCierre" text,
    "MensajeCheckpointId" uuid REFERENCES "Mensajes"("Id"),
    "SecuenciaCheckpoint" bigint NOT NULL DEFAULT 0,
    "Version" bigint NOT NULL CHECK ("Version" > 0),
    "FechaCreacion" timestamptz NOT NULL,
    "FechaCierre" timestamptz,
    CHECK (("Estado" = 'ACTIVA' AND "FechaCierre" IS NULL)
        OR ("Estado" = 'CERRADA' AND "FechaCierre" IS NOT NULL AND "MotivoCierre" IS NOT NULL))
);

CREATE UNIQUE INDEX "UX_Sesion_Activa" ON "SesionesAgentes"
    ("ConversacionId", "AgenteId", "Alcance") WHERE "Estado" = 'ACTIVA';

ALTER TABLE "Ejecuciones" ADD COLUMN "SesionId" uuid REFERENCES "SesionesAgentes"("Id");

COMMIT;
