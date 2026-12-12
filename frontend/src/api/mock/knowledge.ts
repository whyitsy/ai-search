import { knowledge, type MockDoc } from './model'

/** Technical notes for the knowledge-centre part of the demo. */
export const MOCK_KNOWLEDGE: MockDoc[] = [
  knowledge(
    'panax-ginseng-guide',
    'Panax Ginseng: A Complete Guide',
    'Panax ginseng (Asian ginseng) is one of the most studied medicinal roots. Its characteristic ginsenosides, including Rg1, Re, and Rb1, are used as markers for identity and quality. Buyers should check species name, root age, processing method, and a recent certificate of analysis. American ginseng (Panax quinquefolius) is a different species and should not be substituted without disclosure.',
  ),
  knowledge(
    'ginseng-quality-guide',
    'Ginseng Quality: What to Look For',
    'Ginseng quality depends on species, cultivation age, root part, drying method, and storage. A useful specification includes ginsenoside assay, moisture, ash, pesticide residues, and heavy metals. Visual inspection can reveal mould, insect damage, or excessive fiber. Red ginseng is steam-processed, which changes colour and the ginsenoside profile.',
  ),
  knowledge(
    'cinnamon-cassia-vs-ceylon',
    'Cinnamon: Cassia vs Ceylon',
    'Cassia cinnamon (Cinnamomum cassia) has a thick, single-layer bark and a stronger, sweeter flavour than Ceylon cinnamon. Cassia naturally contains more coumarin, so food applications should monitor intake. Both spices are identified by bark morphology and essential-oil composition. Cinnamaldehyde is the main volatile marker in cassia.',
  ),
  knowledge(
    'how-herbal-medicines-are-tested',
    'How Herbal Medicines Are Tested',
    'Herbal testing combines identity, purity, and potency checks. Identity testing uses macroscopic and microscopic examination plus chromatographic fingerprints. Purity testing covers pesticide residues, heavy metals, microbiology, and foreign matter. Potency testing measures marker compounds by validated HPLC or GC methods. A complete certificate of analysis brings these results together.',
  ),
  knowledge(
    'pesticide-residues-in-herbs',
    'Understanding Pesticide Residues in Herbal Materials',
    'Herbs can carry pesticide residues from cultivation, storage, or processing. Multi-residue methods using GC-MS/MS and LC-MS/MS screen for hundreds of compounds in a single run. Sample preparation is critical because herbal matrices contain pigments, oils, and polyphenols that can interfere with analysis. Results are reported against pharmacopoeial maximum residue limits.',
  ),
  knowledge(
    'reishi-traditional-use',
    'Reishi Mushroom: Traditional Use and Modern Research',
    'Reishi (Ganoderma lucidum) has a long history in East Asian medicine and is now used in extracts, powders, and beverages. Quality assessment considers fruiting body versus mycelium, beta-glucan content, and triterpene profile. Controlled cultivation reduces variability and heavy-metal risk. Reishi is not a substitute for medical treatment.',
  ),
  knowledge(
    'extract-standardization-guide',
    'Herbal Extract Standardization Explained',
    'A standardized extract is defined by a measurable marker compound or marker group, not just by extraction ratio. Specifications typically include assay range, moisture, ash, particle size, and microbial limits. Reference standards and validated analytical methods make the specification meaningful. Buyers should ask whether the marker is native to the plant or added.',
  ),
  knowledge(
    'homology-of-medicine-and-food',
    'The Homology of Medicine and Food',
    'In traditional Chinese practice, many ingredients are used both as food and as medicine. Goji berries, Chinese yam, lotus seed, and longan are familiar examples. Modern regulation distinguishes food ingredients from medicinal products by claims, dosage, and processing. Quality testing is still essential because the same raw material can serve both categories.',
  ),
]
