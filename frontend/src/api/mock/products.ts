import type { MockDoc } from './model'
import { MOCK_SINGLE_HERBS } from './products-single-herbs'
import { MOCK_SPECIALTY_PRODUCTS } from './products-specialty'

/** Curated product subset of the public test catalogue. */
export const MOCK_PRODUCTS: MockDoc[] = [
  ...MOCK_SINGLE_HERBS,
  ...MOCK_SPECIALTY_PRODUCTS,
]
