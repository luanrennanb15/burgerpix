import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm, type FieldValues, type Path, type UseFormSetError } from 'react-hook-form'
import { Link, useNavigate, useSearchParams } from 'react-router-dom'
import { toast } from 'sonner'
import { z } from 'zod'
import { ApiError } from '../api/client'
import { api } from '../api/endpoints'
import type { AuthResponse } from '../api/types'
import { useAuth } from '../auth/useAuth'
import { Field } from '../components/common'
import { describedBy, safeRedirect } from '../lib/forms'
import styles from './AuthPages.module.css'

const loginSchema = z.object({
  email: z.email('Informe um e-mail válido.'),
  password: z.string().min(1, 'Informe sua senha.'),
})

const registerSchema = z.object({
  name: z.string().trim().min(2, 'Informe seu nome.').max(80, 'Use até 80 caracteres.'),
  email: z.email('Informe um e-mail válido.'),
  password: z
    .string()
    .min(8, 'A senha precisa ter pelo menos 8 caracteres.')
    .max(72, 'Use até 72 caracteres.')
    .regex(/[A-Za-z]/, 'A senha precisa ter pelo menos uma letra.')
    .regex(/\d/, 'A senha precisa ter pelo menos um número.'),
})

type LoginForm = z.infer<typeof loginSchema>
type RegisterForm = z.infer<typeof registerSchema>

/** Depois de logar, volta para onde a pessoa estava (ex.: o checkout). */
function useAfterAuth() {
  const { signIn } = useAuth()
  const navigate = useNavigate()
  const [params] = useSearchParams()
  const redirect = safeRedirect(params.get('redirect'))

  return {
    redirect,
    complete: (auth: AuthResponse, message: string) => {
      signIn(auth)
      toast.success(message)
      navigate(redirect, { replace: true })
    },
  }
}

/** Joga os erros de campo da API nos campos do formulário; devolve a mensagem geral, se sobrar. */
function applyApiErrors<T extends FieldValues>(error: unknown, fields: Path<T>[], setError: UseFormSetError<T>): string | null {
  if (error instanceof ApiError) {
    const matched = Object.entries(error.fieldErrors).filter(([field]) => (fields as string[]).includes(field))
    matched.forEach(([field, message]) => setError(field as Path<T>, { message }))
    if (matched.length > 0) return null
    return error.message
  }
  return 'Algo deu errado. Tente novamente.'
}

export function LoginPage() {
  const { redirect, complete } = useAfterAuth()
  const [formError, setFormError] = useState<string | null>(null)
  const { register, handleSubmit, setError, formState: { errors } } = useForm<LoginForm>({
    resolver: zodResolver(loginSchema),
  })

  const login = useMutation({
    mutationFn: api.login,
    onSuccess: (auth) => complete(auth, `Bem-vindo de volta, ${auth.user.name.split(' ')[0]}.`),
    onError: (error) => setFormError(applyApiErrors(error, ['email', 'password'], setError)),
  })

  return (
    <div className="page">
      <div className={styles.wrap}>
        <form
          className={`paper ${styles.panel}`}
          noValidate
          onSubmit={handleSubmit((values) => {
            setFormError(null)
            login.mutate(values)
          })}
        >
          <h1>Entrar</h1>
          {redirect === '/checkout' && <p>Entre na sua conta para fechar o pedido. Sua comanda continua salva.</p>}

          <Field id="email" label="E-mail" error={errors.email?.message}>
            <input
              id="email"
              type="email"
              autoComplete="email"
              aria-invalid={!!errors.email}
              aria-describedby={describedBy('email', errors.email?.message)}
              {...register('email')}
            />
          </Field>
          <Field id="password" label="Senha" error={errors.password?.message}>
            <input
              id="password"
              type="password"
              autoComplete="current-password"
              aria-invalid={!!errors.password}
              aria-describedby={describedBy('password', errors.password?.message)}
              {...register('password')}
            />
          </Field>

          {formError && (
            <p className="notice" role="alert">
              {formError}
            </p>
          )}

          <button type="submit" className="btn btn--large btn--block" disabled={login.isPending}>
            {login.isPending ? 'Entrando…' : 'Entrar'}
          </button>
          <p className={styles.switch}>
            Ainda não tem conta?{' '}
            <Link to={`/cadastro?redirect=${encodeURIComponent(redirect)}`}>Criar conta</Link>
          </p>
        </form>
      </div>
    </div>
  )
}

export function RegisterPage() {
  const { redirect, complete } = useAfterAuth()
  const [formError, setFormError] = useState<string | null>(null)
  const { register, handleSubmit, setError, formState: { errors } } = useForm<RegisterForm>({
    resolver: zodResolver(registerSchema),
  })

  const signUp = useMutation({
    mutationFn: api.register,
    onSuccess: (auth) => complete(auth, `Conta criada. Bom apetite, ${auth.user.name.split(' ')[0]}!`),
    onError: (error) => setFormError(applyApiErrors(error, ['name', 'email', 'password'], setError)),
  })

  return (
    <div className="page">
      <div className={styles.wrap}>
        <form
          className={`paper ${styles.panel}`}
          noValidate
          onSubmit={handleSubmit((values) => {
            setFormError(null)
            signUp.mutate(values)
          })}
        >
          <h1>Criar conta</h1>

          <Field id="name" label="Nome" error={errors.name?.message}>
            <input
              id="name"
              autoComplete="name"
              aria-invalid={!!errors.name}
              aria-describedby={describedBy('name', errors.name?.message)}
              {...register('name')}
            />
          </Field>
          <Field id="email" label="E-mail" error={errors.email?.message}>
            <input
              id="email"
              type="email"
              autoComplete="email"
              aria-invalid={!!errors.email}
              aria-describedby={describedBy('email', errors.email?.message)}
              {...register('email')}
            />
          </Field>
          <Field
            id="password"
            label="Senha"
            error={errors.password?.message}
            hint="Pelo menos 8 caracteres, com letras e números."
          >
            <input
              id="password"
              type="password"
              autoComplete="new-password"
              aria-invalid={!!errors.password}
              aria-describedby={describedBy('password', errors.password?.message, 'hint')}
              {...register('password')}
            />
          </Field>

          {formError && (
            <p className="notice" role="alert">
              {formError}
            </p>
          )}

          <button type="submit" className="btn btn--large btn--block" disabled={signUp.isPending}>
            {signUp.isPending ? 'Criando conta…' : 'Criar conta'}
          </button>
          <p className={styles.switch}>
            Já tem conta? <Link to={`/entrar?redirect=${encodeURIComponent(redirect)}`}>Entrar</Link>
          </p>
        </form>
      </div>
    </div>
  )
}
