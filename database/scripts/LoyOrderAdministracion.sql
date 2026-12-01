-- Requisito 19 y E17: ampliación no destructiva, ejecutar tras LoyOrderEsquema.sql.
BEGIN;
ALTER TABLE public.restaurante ADD COLUMN IF NOT EXISTS permite_domicilio BOOLEAN NOT NULL DEFAULT TRUE;
ALTER TABLE public.restaurante ADD COLUMN IF NOT EXISTS permite_recoleccion BOOLEAN NOT NULL DEFAULT TRUE;
ALTER TABLE public.restaurante DROP CONSTRAINT IF EXISTS restaurante_al_menos_una_entrega;
ALTER TABLE public.restaurante ADD CONSTRAINT restaurante_al_menos_una_entrega CHECK (permite_domicilio OR permite_recoleccion);
CREATE INDEX IF NOT EXISTS idx_pedido_dashboard_estado_fecha ON public.pedido(estado,fecha_entrega);
CREATE INDEX IF NOT EXISTS idx_detalle_pedido_variante ON public.detalle_pedido(id_variante,id_pedido);
COMMIT;
