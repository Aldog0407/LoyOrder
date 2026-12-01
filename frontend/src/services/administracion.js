import { peticionAutenticada } from '../auth.js';

export const consultarDashboard = fecha => peticionAutenticada(`/admin/dashboard${fecha ? `?fecha=${encodeURIComponent(fecha)}` : ''}`, null, 'GET');
export const listarUsuarios = () => peticionAutenticada('/admin/usuarios', null, 'GET');
export const guardarPermisos = (id, datos) => peticionAutenticada(`/admin/usuarios/${id}/permisos`, datos);
export const obtenerConfiguracionReal = () => peticionAutenticada('/admin/configuracion', null, 'GET');
export const guardarConfiguracionReal = datos => peticionAutenticada('/admin/configuracion', datos);
export const guardarCajaReal = datos => peticionAutenticada('/admin/configuracion/impresora', datos);
export const probarCajaReal = () => peticionAutenticada('/impresion/caja/prueba', {});
