import type { ContentType } from '../types'

export const MOCK_SITE = 'https://test-site.141154.cd-web.org'

export interface MockDoc {
  id: string
  title: string
  url: string
  contentType: ContentType
  catNo?: string
  productCategory?: string
  detailCategory?: string
  characteristic?: string
  body: string
}

export function product(
  slug: string,
  title: string,
  catNo: string,
  productCategory: string,
  detailCategory: string,
  characteristic: string,
  body: string,
): MockDoc {
  return {
    id: `product-${slug}`,
    title,
    url: `${MOCK_SITE}/${slug}.html`,
    contentType: 'product',
    catNo,
    productCategory,
    detailCategory,
    characteristic,
    body,
  }
}

export function service(slug: string, title: string, body: string): MockDoc {
  return {
    id: `service-${slug}`,
    title,
    url: `${MOCK_SITE}/${slug}.html`,
    contentType: 'service',
    body,
  }
}

export function knowledge(slug: string, title: string, body: string): MockDoc {
  return {
    id: `knowledge-${slug}`,
    title,
    url: `${MOCK_SITE}/${slug}.html`,
    contentType: 'knowledge',
    body,
  }
}
