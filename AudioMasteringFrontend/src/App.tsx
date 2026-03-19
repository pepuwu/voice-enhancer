import { useEffect, useMemo, useState, type ChangeEvent, type DragEvent } from 'react'
import './landing.css'

type Preset =
  | 'podcast-clean'
  | 'instagram-voice'
  | 'warm-narration'
  | 'crisp-voiceover'
  | 'broadcast-strong'

// Cambiá el backend aquí si lo necesitás (o usá VITE_BACKEND_BASE_URL en env).
const BACKEND_BASE_URL =
  import.meta.env.VITE_BACKEND_BASE_URL?.toString() || 'http://127.0.0.1:5005'

const PRESETS: Array<{ label: string; value: Preset }> = [
  { label: 'Podcast Clean', value: 'podcast-clean' },
  { label: 'Instagram Voice', value: 'instagram-voice' },
  { label: 'Warm Narration', value: 'warm-narration' },
  { label: 'Crisp Voiceover', value: 'crisp-voiceover' },
  { label: 'Broadcast Strong', value: 'broadcast-strong' },
]

function App() {
  const [file, setFile] = useState<File | null>(null)
  const [preset, setPreset] = useState<Preset>('podcast-clean')
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const [originalUrl, setOriginalUrl] = useState<string | null>(null)
  const [masterUrl, setMasterUrl] = useState<string | null>(null)
  const [dragOver, setDragOver] = useState(false)

  const fileInfo = useMemo(() => {
    if (!file) return null
    const ext = file.name.split('.').pop()?.toLowerCase() || ''
    return { ext, size: file.size }
  }, [file])

  const revokeUrl = (url: string | null) => {
    if (!url) return
    try {
      URL.revokeObjectURL(url)
    } catch {
      // best-effort
    }
  }

  const setNewFile = (next: File | null) => {
    setError(null)
    revokeUrl(originalUrl)
    revokeUrl(masterUrl)

    setOriginalUrl(next ? URL.createObjectURL(next) : null)
    setMasterUrl(null)
    setFile(next)
  }

  useEffect(() => {
    return () => {
      revokeUrl(originalUrl)
      revokeUrl(masterUrl)
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  const isSupportedAudioFile = (f: File) => {
    const ext = f.name.split('.').pop()?.toLowerCase()
    return ext === 'wav' || ext === 'mp3'
  }

  const onFileInputChange = (e: ChangeEvent<HTMLInputElement>) => {
    const next = e.target.files?.[0] ?? null
    if (!next) return setNewFile(null)
    if (!isSupportedAudioFile(next)) {
      setError('Formato no soportado. Usa un archivo .wav o .mp3.')
      return
    }
    setNewFile(next)
  }

  const onDrop = (e: DragEvent<HTMLDivElement>) => {
    e.preventDefault()
    setDragOver(false)

    const next = e.dataTransfer.files?.[0] ?? null
    if (!next) return

    if (!isSupportedAudioFile(next)) {
      setError('Formato no soportado. Usa un archivo .wav o .mp3.')
      return
    }

    setNewFile(next)
  }

  const onDragOver = (e: DragEvent<HTMLDivElement>) => {
    e.preventDefault()
    setDragOver(true)
  }

  const onDragLeave = () => setDragOver(false)

  const handleMaster = async () => {
    setError(null)
    if (!file) {
      setError('Selecciona un archivo de audio primero.')
      return
    }

    setLoading(true)
    revokeUrl(masterUrl)
    setMasterUrl(null)

    try {
      const form = new FormData()
      form.append('file', file)
      form.append('preset', preset)

      const res = await fetch(`${BACKEND_BASE_URL}/api/master`, {
        method: 'POST',
        body: form,
      })

      if (!res.ok) {
        const text = await res.text().catch(() => '')
        throw new Error(
          `Error del backend (${res.status}). ${text || res.statusText}`
        )
      }

      const blob = await res.blob()
      const url = URL.createObjectURL(blob)
      setMasterUrl(url)
    } catch (err) {
      const message = err instanceof Error ? err.message : 'Error desconocido'
      setError(message)
    } finally {
      setLoading(false)
    }
  }

  const handleDownload = () => {
    if (!masterUrl) return

    const a = document.createElement('a')
    a.href = masterUrl
    a.download = 'mastered.wav'
    a.click()
  }

  return (
    <div className="appShell">
      <header className="hero">
        <div className="heroInner">
          <h1>Audio Mastering</h1>
          <p>Procesa tu track con presets simples y consistentes.</p>
        </div>
      </header>

      <main className="card">
        <section className="section">
          <div className="sectionTitle">Upload</div>

          <div
            className={`dropZone ${dragOver ? 'dragOver' : ''}`}
            onDragOver={onDragOver}
            onDragLeave={onDragLeave}
            onDrop={onDrop}
          >
            <input
              id="fileInput"
              type="file"
              accept=".wav,.mp3,audio/wav,audio/mpeg"
              onChange={onFileInputChange}
              style={{ display: 'none' }}
            />

            {!file ? (
              <label
                htmlFor="fileInput"
                className="dropText"
                onClick={() => setDragOver(false)}
              >
                Arrastra y suelta un archivo aquí
                <div className="dropHint">o selecciona desde tu dispositivo</div>
              </label>
            ) : (
              <div className="fileRow">
                <div className="fileMeta">
                  <div className="fileName">{file.name}</div>
                  {fileInfo ? (
                    <div className="fileSub">
                      {fileInfo.ext.toUpperCase()} •{' '}
                      {(fileInfo.size / 1024 / 1024).toFixed(2)} MB
                    </div>
                  ) : null}
                </div>

                <label htmlFor="fileInput" className="linkButton">
                  Cambiar
                </label>
              </div>
            )}
          </div>
        </section>

        <section className="section">
          <div className="sectionTitle">Preset</div>

          <div className="field">
            <select
              value={preset}
              onChange={(e) => setPreset(e.target.value as Preset)}
              className="select"
              disabled={loading}
            >
              {PRESETS.map((p) => (
                <option key={p.value} value={p.value}>
                  {p.label}
                </option>
              ))}
            </select>
          </div>
        </section>

        <section className="section">
          <button
            type="button"
            className="primaryButton"
            onClick={handleMaster}
            disabled={loading || !file}
          >
            {loading ? 'Procesando...' : 'Master my track'}
          </button>

          {error ? (
            <div className="errorBox" role="alert">
              {error}
            </div>
          ) : null}
        </section>

        <section className="section audios">
          <div className="audioBlock">
            <div className="sectionTitleSmall">Before</div>
            {originalUrl ? (
              <audio controls src={originalUrl} className="audioEl" />
            ) : (
              <div className="emptyText">Sube un archivo para escucharlo.</div>
            )}
          </div>

          <div className="audioBlock">
            <div className="sectionTitleSmall">After</div>
            {masterUrl ? (
              <audio controls src={masterUrl} className="audioEl" />
            ) : (
              <div className="emptyText">
                El resultado aparecerá aquí después del masterizado.
              </div>
            )}
          </div>
        </section>

        <section className="section downloadRow">
          <button
            type="button"
            className="secondaryButton"
            onClick={handleDownload}
            disabled={!masterUrl}
          >
            Download master
          </button>
        </section>
      </main>

      <footer className="footer">
        <span>FFmpeg presets • MVP sin login</span>
      </footer>
    </div>
  )
}

export default App
