/// <reference types="vite/client" />
declare module '*.vue' {
  import type { DefineComponent } from 'vue'
  const component: DefineComponent<object, object, unknown>
  export default component
}
declare const __VERSION_APP__: string
interface ImportMetaEnv { readonly VITE_API_URL: string }
