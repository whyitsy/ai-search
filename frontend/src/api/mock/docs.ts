import type { MockDoc } from './model'
import { MOCK_PRODUCTS } from './products'
import { MOCK_SERVICES } from './services'
import { MOCK_KNOWLEDGE } from './knowledge'

export const MOCK_DOCS: MockDoc[] = [
  ...MOCK_PRODUCTS,
  ...MOCK_SERVICES,
  ...MOCK_KNOWLEDGE,
]

export const MOCK_CONTENT_TYPE_LABEL: Record<string, string> = {
  product: 'Product',
  service: 'Service',
  knowledge: 'Knowledge',
}
