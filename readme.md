# ***After Solar System***

_“每当我找不到存在的意义，每当我迷失在黑夜里，夜空中最亮的星，请照耀我前行”_

_<p align="right">- 《夜空中最亮的星》 </p>_

![ASS](https://github.com/YWMKerman/AfterSolarSystem/assets/78585019/4296f77e-ea1f-4f89-b50a-a8101aedf2b7)


***
# ***Introduction***

  `AfterSolarSystem` (`ASS` for short) This is a KSP plugin that allows you to witness the last glorious moment of the sun in a parallel montage method, and also a fan work of `RealSolarSystem` and `BeforeSolarSystem`.

  `AfterSolarSystem` is set roughly 6.1 billion years in the future, with the Sun in its subgiant phase. As it expands and grows brighter, increasing solar heating is beginning to transform the icy worlds of the outer solar system.

As warming releases volatiles from the ice, Europa, Ganymede, and Callisto have begun to develop thin atmospheres. Their surfaces remain cold and frozen, marked by fractures, troughs, and ancient impact scars. Europa's weakening geological activity leaves its surface rougher and less frequently renewed, while Ganymede and Callisto retain vast expanses of ice and rock beneath their tenuous skies.

Farther out, Titan's former methane lakes have evaporated as temperatures rise, leaving dry lakebeds, ancient shorelines, and channels that preserve evidence of past liquid flows. Methane released into its atmosphere contributes to a changing climate, but the surface remains deeply cold and its water ice is still frozen.

Around Neptune, warming has begun to melt some of Triton's nitrogen ice. Small, scattered lakes of liquid nitrogen occupy a few low-lying depressions among its broad, smooth ice plains, beneath a thin nitrogen atmosphere. Most of the plains remain solid ice, so finding these isolated lakes is part of the journey.

Beyond Neptune, the Sun's influence reaches even the distant trans-Neptunian objects. Stronger sunlight gradually releases frozen volatiles through sublimation, giving some of these remote worlds tenuous atmospheres and changing landscapes.

The four rocky planets in the On the other hand solar system are now heading towards hell. The Earth, once our home, has become a scorching hot world as its oceans boil and evaporate under the influence of the sun and its atmosphere disappears. As for Mars, which is a little further away, although the last humans still reside here at this moment, the environment on Mars gradually becomes harsh: the oceans begin to approach the boiling point and the temperature soars. It won't be long before it will become hell.All humans residing on Mars will be forced to leave Mars and go to Titan. However, going to Titan is not the best option, because there are only less than 100 million years of worlds left for us there, so leaving the solar system is the best option.

***Let's take action.***

## ***Advantages Compared to RealSolorSystem***
![Uranus_island](https://github.com/user-attachments/assets/c01a3aa0-a3d2-47c7-8da4-c999a106c4eb)

AfterSolarSystem explores the solar system during the Sun's subgiant phase, and allows users to enable or disable sci-fi scenarios in    "***Settings.cfg***"   These include allowing you to dive into the core of an ice giant like Neptune, hypothesize that the Sun has captured a super-Earth, explore the distant ninth planet, and more.  In addition to these, you can also visit the ruins and huge vegetation on Titan, or move your space center to the satellites of these gas planets, such as Callisto, Titan.    Of course, by default, the game will start from Mars, which is already habitable.


ASS ensures the minimum occupation of system resources by allocating resources as reasonably as possible, while showing the most powerful visual effects to the greatest extent possible so as to reach at least the level of RealSolarSystem+RVE，So, how does it optimize your system resource usage?

1. The texture resolution is customized for each celestial body depending on the specific characteristics of the planet.
2. The features on the planetary surface are compressed to the maximum extent without affecting the visual effect.
3. Most unnecessary collision boxes are turned off to further optimize performance.
4. The cloud shadows will be turned off and the cloud sampling rate will be made lower if you have `StockVolumetricClouds` or `EnvironmentalVisualEnhancements` installed.
5. ASS avoids loading invisible celestial bodies by adopting the `OnDemand` loading method.

ASS balances performance and visual effects so that low-performance computers can run it smoothly.

***

# ***Compatibility***
<img width="2687" height="1444" alt="ASS27New_Remains" src="https://github.com/user-attachments/assets/be08fa26-f7af-4aea-a190-f483ab1718da" />



### ***AfterSolarSystem is compatible with (or provides support for) the following mods***

- Scatterer
- EnvironmentalVisualEnhancements
- Distant Object Enhancement
- Parallax Continued 
- PlanetShine
- Sigma Replacements (Skybox)

- KerbalKonstructs
- FerramAerospaceResearch
- Principia
- Kerbalism

### ***AfterSolarSystem is not compatible with the following mods***
- External visual mods (RVE, RSSVE, EVO, etc.)
- External planet mods (RealSolarSystem, AfterKerbin, BeyondHome, etc.)

## ***Hardware requirements***

I used R9-5950X + 32GB RAM + RTX2080Ti and MacBook Pro A2442（AppleSilicon M1 Pro  32G RAM）to make and run my mod.  

But I suggest that your hardware environment needs to meet the following requirements:

- ***CPU has at least 2 cores and 4 threads.***
- ***At least 8-16GB or more RAM***
- ***Have a graphics card with at least 1-2GB VRAM.***


***

#  ***Installation***
![main](https://github.com/user-attachments/assets/a5dae1f4-402a-4fef-afb6-33d50d8e2b43)
### ***Requirements***
- [AfterSolarSystem](https://github.com/YWMKerman/AfterSolarSystem/releases)
- [AfterSolarSystem-Textures](https://github.com/YWMKerman/AfterSolarSystem/releases)
- [Kopernicus](https://github.com/Kopernicus/Kopernicus/releases)
- [Better Heightmap Algorithm](https://github.com/pkmniako/Kopernicus_VertexMitchellNetravaliHeightMap/releases)
- [KSPCommunityFixes](https://github.com/KSPModdingLibs/KSPCommunityFixes/releases)
- [AdvancedPQSTools](https://github.com/CharonSSS/AdvancedPQSTools/releases/tag/v1.2)

**↑ Download the files above and unzip them, then copy them into [KSP_Root]/GameData**

#### ***before opening the game:***
- If you installed [Principia](https://github.com/mockingbirdnest/Principia), you must ***DELETE*** the file named "*initial_state_jd_2433282_500000000*" !!! It is located in "GameData/Principia/real_solar_system"

#### ***In-game settings***

- *Upon starting the game ***MUST*** go to settings and Enable terrain scatters and turn the density up to 100% for key features of the mod to work!*

***

# ***Contact or learn more***
![Venus](https://github.com/user-attachments/assets/c6bd1816-c96a-423e-b975-3a63df90e46d)
## ***Questions and Answers***

### **Q: Isn’t the Sun’s lifetime about 10 billion years? Why does AfterSolarSystem start at around 6.1 billion years in the future?**

A: The often-quoted “10 billion year lifetime” refers only to the Sun’s main-sequence phase, when it steadily fuses hydrogen into helium. After this, the Sun enters new evolutionary stages—subgiant, red giant, and asymptotic giant branch (AGB)—before finally becoming a white dwarf. These later phases together last only a fraction of the Sun’s total lifetime, but they are also the most dramatic and transformative.

In AfterSolarSystem, the setting begins roughly 6.1 billion years in the future, with the Sun in its subgiant phase. This setting balances the mod's imagined future with gameplay: the inner planets are heating up, while icy moons and dwarf planets develop new atmospheres and changing volatile cycles. Much greater stellar expansion still lies ahead.



### **Q: Why does the Sun look so small in the AfterSolarSystem mod? Shouldn’t its radius expand to Earth’s orbit at the end of its life?**
 
   A: In reality, the Sun will eventually expand to a radius of about 1 AU during the AGB phase before contracting into a white dwarf. I actually considered implementing this in the 2020 pilot version of ASS, but it turned out to be impractical for several reasons:
	
 -	Gameplay balance – With the Sun’s radius set to 1 AU, the habitable zone would shift far beyond Pluto. Combined with the Sun losing about 45–50% of its mass, Neptune’s orbital period would stretch to over 550 years. Progression would become extremely slow, and unless players were using mods like KSPIE, normal gameplay would be nearly impossible.

- Heat mechanics in KSP – The game calculates heat relative to the star’s surface, not its center. This means that at 1.5 AU you could already encounter absurdly high temperatures—sometimes hotter than a real star’s core. In practice, this makes reaching inner-system bodies like Earth, Mars, or Ceres impossible without cheating, and even stock scientific instruments would fail under those conditions. Timewarp also causes unrealistic heat spikes, making the issue worse.

 -	Rendering issues – Kopernicus unloads objects beyond ~70–80 AU. With a main-sequence star, this isn’t a problem since the Sun is small and dim from that distance. But if the Sun were 1 AU in size, its disk would still appear huge and bright, yet Kopernicus would remove it from the sky. Meanwhile, Scatterer’s lighting and sunflare effects would remain, creating a very strange visual mismatch.
- Scientific plausibility vs. fun – A 1 AU red giant would also strip away the ice and atmospheres of most outer moons and dwarf planets, leaving almost everything as bare rock or lava worlds. That might be realistic, but it would also make the game visually monotonous and less engaging.

For these reasons, ASS focuses on the Sun's subgiant phase. Mercury is heating rapidly, but most of its surface remains solid rock. Europa, Ganymede, and Callisto have developed thin atmospheres above their still-frozen terrain. Titan's former methane lakes have dried up, while some of Triton's nitrogen ice has melted into scattered small lakes among the ice plains. These different responses to an evolving Sun give each destination its own character and offer a varied setting for exploration.
   

### **Q: Why is Jupiter becoming pale or white in ASS, while Saturn still looks yellow-orange?**

A: The difference comes from how their clouds respond to the brightening Sun. In Sudarsky's models, cool **Class I** giants have upper ammonia clouds; the original paper places them at effective temperatures below roughly **150 K**. Warmer **Class II** models, represented by an effective temperature around **250 K** in that study, have gaseous ammonia and clouds dominated by condensed water, especially water ice. With sufficient cloud cover and little absorbing haze, these water clouds can produce a very high visible reflectivity. This is the basis for the pale appearance used in ASS. See [Sudarsky, Burrows & Pinto (2000)](https://arxiv.org/abs/astro-ph/9910504) and the [overview of Sudarsky's gas giant classification](https://en.wikipedia.org/wiki/Sudarsky%27s_gas_giant_classification).

**Jupiter in ASS is depicted as moving toward a Class II-like appearance.** Being closer to the Sun, it receives stronger solar heating than Saturn. Its upper ammonia clouds are becoming less extensive, bright water-cloud bands are more prominent, and the familiar reddish belts are fading. Cooler polar regions still retain some ammonia clouds, making this a gradual transition in the mod's setting.

**Saturn remains in a colder, ammonia-cloud regime.** Its cool outer atmosphere is around **134 K** in ASS, and the mod retains pale ammonia-ice clouds beneath yellow-orange haze. The orange tint comes from the influence of haze and trace coloring substances, rather than being the intrinsic color of pure ammonia ice. Saturn therefore does not need to undergo the same visible transformation at the same time as Jupiter.

These classes describe broad atmospheric regimes. Cloud formation depends on the temperature and pressure throughout the atmosphere, while cloud thickness, particle size, and haze affect the resulting color. Present-day Class I giants can already have water clouds deeper beneath their ammonia clouds; the change concerns which clouds dominate the visible appearance. ASS uses this theory to guide its future setting, with the exact timing, colors, and surviving polar ammonia clouds remaining part of the mod's interpretation. The atmospheric structure is discussed further in [Sudarsky, Burrows & Hubeny (2003)](https://arxiv.org/abs/astro-ph/0210216).


## ***Contact Details***

- [Twitter（X）](https://x.com/SkySnow_01)
- [Youtube](https://www.youtube.com/channel/UClSVMjhtlH6gieyetSRkRbg)
- [Bilibili](https://space.bilibili.com/443343766)  
- Mail ： YWMKerman@gmail.com

  _(If you are bored, feel free to chat with me between 0:00 -15:00 UTC)_

## ***About Me***

   Hey everyone, first of all, thank you very much for reading this text, even though you may not have downloaded our Mod.  I am the earliest author of AfterSolarSystem Mod. My Chinese name is "Xuewen Chen". This is the name I gave to my friend NewoEther. I like it very much. I am from Foshan City, Guangdong Province, China. Of course, you can also assume that I am from Guangzhou City.  Because I really like taking the subway to Guangzhou.    But I was born in an unhappy family, a family full of feudalism, such as patriarchy, preference for sons over daughters, family disputes, selfishness and other issues. 
I was born on October 24, 2003. At birth, I was assigned the gender assigned male. But then when I entered the first grade of elementary school, I discovered that I did not belong to this assigned gender. But at that time, I did not actively come out to my family. But since then, I know that I am a MtF, It has been like this until now. Later, as I grew up, I found that my father and mother were selfish. My father was used to the patriarchal system in the family. He believed that women should serve men humbly. He always valued boys over girls and was afraid that I would have feminine tendencies. In the past, he tried not to allow me to have long hair and tried to make me have a buzz cut. He also deliberately uglified me. For example, during elementary and junior high school, he deliberately asked me to wear shabby clothes when I went out, as if this would allow others to see that I was a man no matter how far away I was. He seemed to think that this would give my family face (Chinese traditional culture values ​​boys over girls). But later, as I grew up, I refused. The most extreme incident in my memory happened in November 2023. At that time, my father asked me to cut my hair short because a stranger said that my hair was long, otherwise he would not be allowed to go home. He didn't care that my mental health had been much worse before that, and he didn't care whether I was happy or not...   When I was in elementary school, junior high school, and vocational school, I suffered humiliation almost every day. They insulted me because I was black, a primary school student, etc. This was because all this came from my parents’ upbringing logic. They thought that I was still very young at that time and didn’t need to I have my own phone number and personal social media account, and I don't have my own mobile communication device, but this makes me completely an alien. They always say that you should hang out with your classmates more, but if you don’t have a mobile phone or a social media account, how will you contact your classmates? Is it possible that in the 21st century, you still write letters to contact classmates in the same city? Whenever the school organizes outings, the classmates around me all bring their mobile phones to take photos and share them, but I am the only one who walks in the scenic spot with nothing. When I graduated, my personal contact information was completely blank. In such an environment, my inferiority complex became more and more serious, I became more and more uncomfortable, my studies began to deteriorate, and I began to become useless.

Especially after I went to vocational school, my mental health deteriorated drastically and I suffered from severe depression and anxiety. At that time, I did not do well in the high school entrance examination. They forced me to enroll in a cheap and extremely remote school, telling me to earn money for further education. That was the beginning of the worst four years of my life. I was enrolled in an automation major. This major was forcibly chosen by my father because he felt that I, as a boy, should study this because my father was also in this field (other than that, it saves money). ? ) But they didn’t understand it carefully before signing up for this major. For example, I suffer from color deficiency and cannot distinguish between yellow and green. This drawback will prevent me from pursuing this major. In addition, mathematics is my worst subject. My father blindly chose this major without understanding my various drawbacks, instead of choosing an art major based on my interests, such as painting, design, etc. (It may also be that they think painting costs money, which does not meet their premise of wanting me to grow up at the lowest cost). After arriving at the school, I was upset after only one week of classes because the school was very bad, with campus violence, students smoking, drinking, pornography, and gambling. The police came 2-3 times a month on average. In addition, the quality of the students was low. During my first week at this school, I encountered a lot of people verbally and physically attacking me, calling me a nigger. When I got home, I told them in a sad tone that I wanted to change my major or change schools (they seemed to reject my request on the grounds that they couldn’t spoil their children, and they even scolded me and made me cry). But at that time, changing majors was free, and they were unwilling to do so. Their strategy was to delay and try to dilute the problem with time, but unfortunately this could not be done. I suffered humiliation almost every day after that. My mental condition has deteriorated greatly over the past 4 years. But at the same time, I met a friend on the Internet, he is a cisgender male Muna, from our online communication, I learned that he lives in a happy family with the care and love of his family. Rather than being like my mother who only cared about my physical health, I cared about my mental health. In October 2022, I officially started making my AfterSolarSysyem Mod, until now.

My family’s upbringing gave me low self-esteem, pessimism, and fear of making friends. But in 2023, the appearance of a friend changed everything. She is "Yuhan". After meeting her, I learned to open my heart, made many friends, got more space to talk, and got to know more LGBT groups. We also met in Shenzhen together. But at the same time, my mental health was still deteriorating rapidly, and by July and August of 2023. By July and August 2023, I took the initiative to spend nearly 3,000 RMB to invite my mother to the psychiatric department to see a doctor with me. But unfortunately, within a few days, my mother's mind returned to its original state. She only cared about my body and not my mental health. But what I needed most was the care of my mental health. In early October 2023, I was approached by the police for purchasing chemical agents to attempt suicide. When they learned about this, they were not concerned about me at first, but whether there was a record of me or them, and whether it would affect our future lives, lol...

In December 2023, I admit that I was selfish and went to another city to live for half a month without contacting them, but I wanted to restore my mental health more. When I was with them, they only cared about benefits and money, and physical health... Although this made them very worried.   When they found out I was in Chengdu, I had guessed that the first question they would ask was, "Do I not have to go to work?" (In fact, I have more things to hide from them. During that period in 2023, the property management company I first worked for said that my hair was too long and I could not pass the probation period, so I was forced to leave. But later, I even saw employees who dyed their hair or permed their hair. After that, I worked in other companies for about half a month to a month, but later they all said that I was not suitable and were forced to leave.) Until now, I have been doing some simple part-time jobs. For me, being in a closed and noisy place or doing high-intensity physical work all day long is almost unbearable. During the Spring Festival in 2024, my mother told all my relatives that I was depressed, crazy and cutting my hands at home. (That’s the tone that deliberately mocks me)

What's more selfish about my parents is that in 2010, my parents kicked my grandparents out of the house and asked them to buy a new house. Later in 2015, after my grandfather passed away, my grandma lived alone in a house without anyone to accompany her. She was already 80 years old, and my father only came to see her 3-4 times a month. In addition to my father, I was the only one who came back to see her after my part-time job every day. After my grandfather passed away, my mother even hoped that my grandma would die with him... Now, my father and my mother have been sleeping separately, and my grandma lives alone in a house.
In fact, my father, my grandma, and even my grandfather are selfish people, and their brains have been invaded by patriarchal culture.…..

That's all you know about me. If you think I'm a loser and need to criticize me, I will listen patiently. I'm very lonely now, with no one to accompany me. If you are willing, you are welcome to chat with me. Welcome to become best friends or even lovers with me. If you are willing, you are welcome to provide me with some financial support. I will be very grateful to you.

 # ***Help and Support***
 ![Help](https://github.com/YWMKerman/AfterSolarSystem/assets/78585019/937b6677-8614-469b-bc6c-5663ff3690ab)
 _If you recognize my work, or you are willing to provide me with some financial support, you are welcome to scan the QR code below and donate through WeChat Pay or Alipay.  Thank you～_



























