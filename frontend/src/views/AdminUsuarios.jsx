import { useEffect, useState } from 'react';
import { Link } from 'react-router';
import { guardarPermisos, listarUsuarios } from '../services/administracion.js';
import './AdminDashboard.css';

export default function AdminUsuarios() {
  const [usuarios, setUsuarios] = useState([]);
  const [cargando, setCargando] = useState(true);
  const [guardando, setGuardando] = useState(null);
  const [error, setError] = useState('');
  const [aviso, setAviso] = useState('');
  const [revision, setRevision] = useState(0);
  useEffect(() => {
    let activo = true;
    listarUsuarios().then(lista => { if (activo) { setUsuarios(lista); setError(''); } })
      .catch(e => { if (activo) setError(e.message); })
      .finally(() => { if (activo) setCargando(false); });
    return () => { activo = false; };
  }, [revision]);
  const modificar = (id, campo, valor) => setUsuarios(lista => lista.map(u => u.id === id ? { ...u, [campo]: valor } : u));
  async function guardar(u) {
    if (guardando) return;
    setError(''); setAviso(''); setGuardando(u.id);
    try { await guardarPermisos(u.id, { rol: u.rol, activo: u.activo }); setAviso(`Permisos de ${u.nombre} actualizados. La sesión anterior se invalidará.`); }
    catch (e) { setError(e.message); setRevision(n => n + 1); }
    finally { setGuardando(null); }
  }
  return <main className="container page admin-page admin-metricas"><header className="admin-top"><div><span className="eyebrow orange">E15 · ADMINISTRACIÓN</span><h1>Usuarios y permisos</h1><p>Solo empleados del restaurante. No modifica clientes ni crea cuentas administrativas.</p></div><Link className="button outline" to="/admin">Volver</Link></header>
    {cargando && <p role="status">Cargando empleados…</p>}{error && <p className="checkout-error" role="alert">{error}</p>}{aviso && <p role="status" className="settings-hint">{aviso}</p>}
    {!cargando && !usuarios.length && !error && <p className="surface admin-metricas-vacio">No se encontraron empleados administrables.</p>}
    {!!usuarios.length && <section className="surface table-section"><div className="table-scroll"><table><thead><tr><th>Empleado</th><th>Correo</th><th>Rol</th><th>Activo</th><th>Acción</th></tr></thead><tbody>
      {usuarios.map(u => <tr key={u.id}><td>{u.nombre}</td><td>{u.correo}</td><td><select aria-label={`Rol de ${u.nombre}`} value={u.rol} disabled={guardando!==null} onChange={e => modificar(u.id,'rol',e.target.value)}><option value="OPERADOR">Operador</option><option value="ADMINISTRADOR">Administrador</option></select></td>
        <td><label><input aria-label={`Cuenta activa de ${u.nombre}`} type="checkbox" checked={u.activo} disabled={guardando!==null} onChange={e => modificar(u.id,'activo',e.target.checked)}/> Activo</label></td>
        <td><button className="button primary" disabled={guardando!==null} onClick={() => guardar(u)}>{guardando===u.id?'Guardando…':'Guardar'}</button></td></tr>)}</tbody></table></div></section>}
  </main>;
}
