import { service, type MockDoc } from './model'

/** Analytical services mirrored from the public test site's services section. */
export const MOCK_SERVICES: MockDoc[] = [
  service(
    'herbal-rapid-analysis',
    'Herbal Rapid Analysis',
    'Herbal rapid analysis covers HPLC, GC, GC-MS, HPLC-MS, UV, and TLC workflows for complex herbal matrices. These methods support identity testing, impurity profiling, and the detection of marker components. Rapid analytical strategies help teams evaluate herbal raw materials and finished products earlier in development.',
  ),
  service(
    'rapid-testing-of-herbal-medicine-routine-indicators',
    'Rapid Testing of Herbal Medicine Routine Indicators',
    'Routine indicator testing covers moisture, ash, extractives, and marker compound content for herbal medicines. Near-infrared and chromatographic screening can shorten turnaround compared with conventional bench methods. Results support incoming quality control and batch release.',
  ),
  service(
    'testing-of-general-properties-of-herbal-medicines',
    'Testing of General Properties of Herbal Medicines',
    'General property testing assesses colour, odour, taste, and macroscopic characteristics of herbal materials. Microscopic identification and physicochemical tests confirm species and processing status. These checks are the first line of quality evaluation for raw herbs.',
  ),
  service(
    'pesticide-residue-testing',
    'Pesticide Residue Testing for Herbal Medicines',
    'Pesticide residue testing screens herbal materials for organochlorine, organophosphorus, and pyrethroid residues. Samples are prepared with QuEChERS-style extraction and analysed by GC-MS/MS and LC-MS/MS. Testing follows pharmacopoeial limits and supports export compliance.',
  ),
  service(
    'heavy-metals-testing',
    'Heavy Metals Testing for Herbal Medicines',
    'Heavy metals testing measures lead, cadmium, arsenic, and mercury in herbal raw materials and extracts. ICP-MS provides low detection limits for routine release testing. Results are compared against pharmacopoeial and customer specifications.',
  ),
  service(
    'fingerprinting-of-herbal-medicines',
    'Fingerprinting of Herbal Medicines',
    'Chromatographic fingerprinting builds a characteristic profile of an herbal material using HPLC or GC. The fingerprint supports species identification, origin comparison, and batch-to-batch consistency. Similarity analysis helps detect adulteration and substitution.',
  ),
  service(
    'quantitative-analysis-of-indicator-components',
    'Quantitative Analysis of Indicator Components',
    'Quantitative analysis measures marker compounds such as ginsenosides, flavonoids, and phenolic acids. Validated HPLC methods are calibrated against reference standards. Assay results support extract standardization and label claims.',
  ),
  service(
    'herbal-extract-standardization',
    'Herbal Extract Standardization Services',
    'Standardization services define extract specifications around marker compounds, extraction ratio, and physical properties. We support method transfer, reference standard selection, and stability-indicating assays. The output is a documented specification suitable for nutraceutical production.',
  ),
  service(
    'microbiological-limit-testing',
    'Microbiological Limit Testing',
    'Microbiological limit testing checks total aerobic count, yeast and mould, and specified pathogens in herbal materials. The service supports food and supplement safety requirements. Samples are handled under controlled laboratory conditions.',
  ),
  service(
    'stability-testing-of-herbal-medicines',
    'Stability Testing of Herbal Medicines',
    'Stability testing evaluates how herbal extracts and powders behave under accelerated and long-term storage conditions. Assay, moisture, and microbiological attributes are monitored over time. The data informs shelf-life claims and packaging decisions.',
  ),
]
