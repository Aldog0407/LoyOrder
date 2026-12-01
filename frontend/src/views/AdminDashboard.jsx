import UiIcon from '../components/UiIcon.jsx';
import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router';
import { consultarDashboard } from '../services/administracion.js';
import { money } from '../utils/formato.js';
import { normalizarDashboard } from '../utils/dashboardModel.js';
import './AdminDashboard.css';

const fechaHoy = () => new Intl.DateTimeFormat('sv-SE', { timeZone: 'America/Mexico_City' }).format(new Date());
export default function AdminDashboard() {
  const [fecha, setFecha] = useState(fechaHoy);
  const [datos, setDatos] = useState(null);
  const [cargando, setCargando] = useState(true);
  const [error, setError] = useState('');
  const [revision, setRevision] = useState(0);
  const refrescar = useCallback(() => { setCargando(true); setRevision(n => n + 1); }, []);
  useEffect(() => {
    let vigente = true;
    consultarDashboard(fecha).then(valor => { if (vigente) { setDatos(normalizarDashboard(valor)); setError(''); } })
      .catch(fallo => { if (vigente) { setDatos(null); setError(fallo.message); } })
      .finally(() => { if (vigente) setCargando(false); });
    return () => { vigente = false; };
  }, [fecha, revision]);
  const cambioFecha = valor => { setFecha(valor); setCargando(true); };
  return <main className="container page admin-page admin-metricas">
    <header className="admin-top"><div><span className="eyebrow orange">PANEL ADMINISTRATIVO</span><h1>Dashboard</h1><p>Consulta las ventas y los pedidos de tu restaurante en la fecha seleccionada.</p></div>
      <div className="admin-metricas-acciones"><label className="settings-field">Fecha<input type="date" value={fecha} max={fechaHoy()} onChange={e => cambioFecha(e.target.value)}/></label>
        <button className="button outline" onClick={refrescar} disabled={cargando}>Actualizar</button><Link className="button outline" to="/admin/reportes">Reportes</Link></div></header>
    {cargando && <p role="status">Consultando indicadores…</p>}
    {error && <div className="surface admin-metricas-error" role="alert"><p>{error}</p><button className="button outline" onClick={refrescar}>Reintentar</button></div>}
    {!cargando && !error && datos && <>
      <div className="kpi-grid">
        <article className="surface kpi"><span className="kpi-icon orange-bg" aria-hidden="true"><UiIcon name="sales"/></span><span>Ventas del día</span><strong>{money(datos.ventasDia)}</strong><small>Pedidos entregados ese día</small></article>
        <article className="surface kpi"><span className="kpi-icon yellow-bg" aria-hidden="true"><UiIcon name="pending"/></span><span>Pedidos pendientes</span><strong>{datos.pedidosPendientes}</strong><small>Pendientes actualmente, no por fecha</small></article>
        <article className="surface kpi"><span className="kpi-icon green-bg" aria-hidden="true"><UiIcon name="success"/></span><span>Pedidos entregados</span><strong>{datos.pedidosEntregados}</strong><small>Pedidos entregados ese día</small></article>
      </div>
      <section className="surface table-section"><div className="table-top"><div><h2>Productos más vendidos</h2><p>Por unidades entregadas durante el día seleccionado</p></div></div>
        {!datos.productosMasVendidos?.length ? <p className="admin-metricas-vacio">Sin ventas entregadas en esta fecha.</p> :
          <div className="table-scroll"><table><thead><tr><th>Producto</th><th>Variante</th><th>Unidades</th><th>Importe</th></tr></thead>
            <tbody>{datos.productosMasVendidos.map(p => <tr key={p.idVariante}><td>{p.producto}</td><td>{p.variante || 'Única'}</td><td>{p.unidades}</td><td>{money(p.importe)}</td></tr>)}</tbody></table></div>}</section>
    </>}
    <div className="admin-metricas-enlaces"><Link className="button outline" to="/admin/usuarios">Usuarios y permisos</Link><Link className="button outline" to="/admin/configuracion">Configuración del restaurante</Link><Link className="button outline" to="/admin/reportes">Reportes PDF / Excel</Link></div>
  </main>;
}
