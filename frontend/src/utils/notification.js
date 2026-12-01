/** Apariencia accesible de notificaciones con los PNG ya presentes. */
export function tipoToast(toast) {
  if (toast?.error || toast?.variant === 'error') return { clase: 'error', icono: 'pending', texto: 'Error' };
  if (toast?.variant === 'warning') return { clase: 'warning', icono: 'pending', texto: 'Atención' };
  if (toast?.variant === 'info') return { clase: 'info', icono: 'menu', texto: 'Información' };
  return { clase: 'success', icono: 'success', texto: 'Listo' };
}
