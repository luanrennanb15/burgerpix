import { Link, NavLink, useNavigate } from 'react-router-dom'
import { useAuth } from '../auth/useAuth'
import styles from './Header.module.css'

export function Header() {
  const { user, isAuthenticated, signOut } = useAuth()
  const navigate = useNavigate()
  const firstName = user?.name.split(' ')[0]

  function handleSignOut() {
    signOut()
    navigate('/')
  }

  return (
    <header className={styles.header}>
      <div className={styles.inner}>
        <Link to="/" className={styles.brand}>
          BurgerPix
        </Link>
        <nav className={styles.nav} aria-label="Principal">
          <NavLink to="/" end className={styles.link}>
            Cardápio
          </NavLink>
          {isAuthenticated ? (
            <>
              <NavLink to="/pedidos" className={styles.link}>
                Meus pedidos
              </NavLink>
              {user?.role === 'operator' && (
                <NavLink to="/operador" className={styles.link}>
                  Painel do operador
                </NavLink>
              )}
              <span className={styles.user}>Olá, {firstName}</span>
              <button type="button" className="link-button" onClick={handleSignOut}>
                Sair
              </button>
            </>
          ) : (
            <NavLink to="/entrar" className={styles.link}>
              Entrar
            </NavLink>
          )}
        </nav>
      </div>
    </header>
  )
}
