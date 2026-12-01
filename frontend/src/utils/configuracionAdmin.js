/** Valida la edición local; el backend vuelve a validar y es la autoridad. */
export function prepararConfiguracionAdmin(datos) {
  if (!datos || !/^([01]\d|2[0-3]):[0-5]\d$/.test(datos.apertura) ||
      !/^([01]\d|2[0-3]):[0-5]\d$/.test(datos.cierre) || datos.apertura === datos.cierre)
    throw new Error('Selecciona horarios de apertura y cierre distintos y válidos.');
  const costoEnvio = Number(datos.costoEnvio);
  if (datos.costoEnvio === '' || !Number.isFinite(costoEnvio) || costoEnvio < 0 || costoEnvio > 10000)
    throw new Error('El costo de envío debe estar entre 0 y 10 000.');
  if (!datos.permiteDomicilio && !datos.permiteRecoleccion)
    throw new Error('Habilita al menos una modalidad de entrega.');
  const metodosActivos = (datos.metodosPago ?? []).filter(p => p.activo && p.vinculado).map(p => p.id);
  if (!metodosActivos.length || new Set(metodosActivos).size !== metodosActivos.length ||
      metodosActivos.some(id => !Number.isSafeInteger(id) || id <= 0))
    throw new Error('Habilita al menos un método de pago vinculado con Loyverse.');
  return { apertura: datos.apertura, cierre: datos.cierre, costoEnvio,
    permiteDomicilio: !!datos.permiteDomicilio, permiteRecoleccion: !!datos.permiteRecoleccion, metodosActivos };
}
