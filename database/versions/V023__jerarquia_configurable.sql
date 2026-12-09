BEGIN;

CREATE TABLE "SupervisionesAgentes" (
    "Id" uuid PRIMARY KEY,
    "OficinaId" uuid NOT NULL REFERENCES "Oficinas"("Id"),
    "AgenteId" uuid NOT NULL REFERENCES "Agentes"("Id"),
    "SupervisorId" uuid REFERENCES "Agentes"("Id"),
    "Version" bigint NOT NULL CHECK ("Version" > 0),
    "VigenteDesde" timestamptz NOT NULL,
    "VigenteHasta" timestamptz,
    CHECK ("SupervisorId" IS NULL OR "SupervisorId" <> "AgenteId"),
    CHECK ("VigenteHasta" IS NULL OR "VigenteHasta" >= "VigenteDesde"),
    UNIQUE ("OficinaId", "AgenteId", "Version")
);

CREATE UNIQUE INDEX "UX_Supervision_Vigente"
    ON "SupervisionesAgentes" ("OficinaId", "AgenteId")
    WHERE "VigenteHasta" IS NULL;

COMMIT;
