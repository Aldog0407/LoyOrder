import { Link } from 'react-router';
import ConfiguracionRestauranteReal from './ConfiguracionRestauranteReal.jsx';
import EdicionMenu from './EdicionMenu.jsx';
import EstacionesConfig from './EstacionesConfig.jsx';
import '../views/AdminDashboard.css';

export default function AdminConfig() {
  return <main className="container page settings-page admin-metricas">
    <header className="settings-heading"><div><span className="eyebrow orange">ADMINISTRACIÓN</span><h1>Configuración del restaurante</h1><p>Administra los horarios, entregas, métodos de pago, impresión y detalles de tu menú.</p></div><Link to="/admin" className="button outline">Volver al dashboard</Link></header>
    <ConfiguracionRestauranteReal/>
    <EdicionMenu/>
    <EstacionesConfig/>
  </main>;
}
