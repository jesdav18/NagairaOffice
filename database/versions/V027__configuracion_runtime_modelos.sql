BEGIN;

ALTER TABLE "Modelos"
    ADD COLUMN "ConfiguracionRuntime" jsonb;

ALTER TABLE "Modelos"
    ADD CONSTRAINT "CK_Modelos_ConfiguracionRuntime_Objeto"
    CHECK ("ConfiguracionRuntime" IS NULL OR jsonb_typeof("ConfiguracionRuntime") = 'object');

COMMIT;
